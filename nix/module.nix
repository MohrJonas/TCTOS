{ config, lib, pkgs, ... }:

let
  inherit (lib) mkEnableOption mkIf mkOption types mapAttrsToList filterAttrs;

  cfg = config.services.tctos;

  repoFeatures = import ./features.nix {
    inherit lib;
    inherit (pkgs) dotnetCorePackages buildDotnetModule;
  };

  tctosConfiguration = pkgs.writeText "tctos-configuration.json" (builtins.toJSON {
    pool = cfg.configuration.pool;
    bridge = cfg.configuration.bridge;
    nonPersistentRoot = cfg.configuration.nonPersistentRoot;
  });

  simlogSource = ../simlog;

  serviceEnv = {
    TCTOS_DATA_ROOT = cfg.dataRoot;
    TCTOS_SOCKET_PATH = cfg.socketPath;
    TCTOS_LOGLEVEL = cfg.logLevel;
  };

  servicePath = [
    pkgs.ansible
    pkgs.systemd
    config.virtualisation.incus.package
    pkgs.xwayland-satellite
  ] ++ cfg.extraPackages;

  socketGroupScript = pkgs.writeShellScript "tctosd-socket-group" ''
    i=0
    while [ $i -lt 100 ]; do
      if [ -S "${cfg.socketPath}" ]; then
        exec ${pkgs.coreutils}/bin/chgrp ${cfg.socketGroup} "${cfg.socketPath}"
      fi
      i=$((i + 1))
      ${pkgs.coreutils}/bin/sleep 0.1
    done
    echo "tctosd socket did not appear at ${cfg.socketPath}" >&2
    exit 1
  '';
in
{
  options.services.tctos = {
    enable = mkEnableOption "the TCTOS daemon (tctosd)";

    package = mkOption {
      type = types.package;
      default = pkgs.callPackage ./package.nix { };
      defaultText = lib.literalExpression "pkgs.callPackage ./package.nix { }";
      description = "The TCTOS package providing tctosd, TCTOS.Components.Shutdown and TCTOS.Components.Snapshot.";
    };

    dataRoot = mkOption {
      type = types.str;
      default = "/var/lib/tctos";
      description = "Value of TCTOS_DATA_ROOT.";
    };

    socketPath = mkOption {
      type = types.str;
      default = "${config.services.tctos.dataRoot}/tctos.socket";
      defaultText = lib.literalExpression ''"''${config.services.tctos.dataRoot}/tctos.socket"'';
      description = "Value of TCTOS_SOCKET_PATH.";
    };

    socketGroup = mkOption {
      type = types.str;
      default = "tctos";
      description = ''
        Group that gets read/write access to the daemon socket. The module
        creates this group. Add users to it with
        `users.users.<name>.extraGroups = [ "tctos" ];`
      '';
    };

    logLevel = mkOption {
      type = types.enum [ "Trace" "Debug" "Information" "Warning" "Error" "Critical" "None" ];
      default = "Information";
      description = "Value of TCTOS_LOGLEVEL.";
    };

    configuration = mkOption {
      type = types.submodule {
        options = {
          pool = mkOption {
            type = types.str;
            description = "Incus storage pool used by TCTOS.";
          };
          bridge = mkOption {
            type = types.str;
            description = "Incus network bridge used by TCTOS.";
          };
          nonPersistentRoot = mkOption {
            type = types.str;
            default = "/run/tctos";
            description = "Directory for non-persistent state. Created by tmpfiles.";
          };
        };
      };
      description = "Contents of <dataRoot>/configuration.json. Written on every start.";
    };

    features = mkOption {
      type = types.attrsOf (types.nullOr (types.either types.path types.package));
      default = repoFeatures;
      defaultText = lib.literalExpression "every TCTOS.Features.* package in the repo";
      example = lib.literalExpression ''
        {
          # Drop a feature that is built in by default.
          x11-unsafe = null;
          # Add a feature from a directory outside the repo.
          my-feature = ./my-feature;
        }
      '';
      description = ''
        Feature directories (containing descriptor.json and feature.dll), keyed
        by the descriptor name. Each is symlinked into <dataRoot>/features/<name>.

        All features from this repo are added by default. Set an entry to
        `null` to leave that feature out.
      '';
    };

    extraPackages = mkOption {
      type = types.listOf types.package;
      default = [ ];
      description = "Extra packages added to the daemon's PATH.";
    };

    shutdownHook = {
      enable = mkOption {
        type = types.bool;
        default = true;
        description = ''
          Run TCTOS.Components.Shutdown when the system stops, via the
          tctos-shutdown oneshot unit.
        '';
      };
    };

    snapshotTimer = {
      enable = mkOption {
        type = types.bool;
        default = false;
        description = ''
          Run TCTOS.Components.Snapshot on a timer, via the tctos-snapshot
          oneshot unit and its tctos-snapshot timer. Each run snapshots every
          container with the same timestamp name.
        '';
      };

      onCalendar = mkOption {
        type = types.str;
        default = "daily";
        example = "*-*-* 03:00:00";
        description = ''
          When the snapshot timer fires, as a systemd OnCalendar expression.
          See systemd.time(7).
        '';
      };
    };
  };

  config = mkIf cfg.enable {
    assertions = [
      {
        assertion = config.virtualisation.incus.enable;
        message = "services.tctos requires virtualisation.incus.enable = true;";
      }
    ];

    users.groups.${cfg.socketGroup} = { };

    # XDG looks for applications/ inside each entry, so the data root is listed, not applications/ itself.
    environment.sessionVariables.XDG_DATA_DIRS = [ cfg.dataRoot ];

    systemd.tmpfiles.rules = [
      "d ${cfg.dataRoot} 0755 root root -"
      "d ${cfg.dataRoot}/features 0755 root root -"
      "d ${cfg.dataRoot}/containers 0755 root root -"
      "d ${cfg.dataRoot}/applications 0755 root root -"
      "L+ ${cfg.dataRoot}/simlog - - - - ${simlogSource}"
      "d ${cfg.configuration.nonPersistentRoot} 0755 root root -"
    ] ++ mapAttrsToList
      (name: dir: "L+ ${cfg.dataRoot}/features/${name} - - - - ${dir}")
      (filterAttrs (_: dir: dir != null) cfg.features);

    systemd.services.tctosd = {
      description = "TCTOS daemon";
      wantedBy = [ "multi-user.target" ];
      after = [ "incus.service" ];
      requires = [ "incus.service" ];
      environment = serviceEnv;
      path = servicePath;

      serviceConfig = {
        # Root: systemd-run/systemctl, X11's `--machine 1000@`, and the root-owned Incus socket.
        User = "root";
        ExecStartPre = [
          "${pkgs.coreutils}/bin/install -m 0644 ${tctosConfiguration} ${cfg.dataRoot}/configuration.json"
          "${pkgs.coreutils}/bin/rm -f ${cfg.socketPath}"
        ];
        ExecStart = "${cfg.package}/bin/tctosd";
        ExecStartPost = "${socketGroupScript}";
        # The graceful shutdown path only listens for SIGINT.
        KillSignal = "SIGINT";
        TimeoutStopSec = "5min";
        Restart = "on-failure";
      };
    };

    systemd.services.tctos-shutdown = mkIf cfg.shutdownHook.enable {
      description = "TCTOS shutdown hook";
      wantedBy = [ "multi-user.target" ];
      # Also ordered after incus-startup: its ExecStop runs incusd shutdown, which answers
      # instance state changes with 503. This hook has to stop the containers before that.
      after = [ "tctosd.service" "incus.service" "incus-startup.service" ];
      environment = serviceEnv;
      path = servicePath;

      serviceConfig = {
        Type = "oneshot";
        RemainAfterExit = true;
        ExecStart = "${pkgs.coreutils}/bin/true";
        ExecStop = "${cfg.package}/bin/TCTOS.Components.Shutdown";
        TimeoutStopSec = "5min";
      };
    };

    systemd.services.tctos-snapshot = mkIf cfg.snapshotTimer.enable {
      description = "TCTOS container snapshot";
      after = [ "incus.service" ];
      requires = [ "incus.service" ];
      environment = serviceEnv;
      path = servicePath;

      serviceConfig = {
        Type = "oneshot";
        User = "root";
        ExecStart = "${cfg.package}/bin/TCTOS.Components.Snapshot";
      };
    };

    systemd.timers.tctos-snapshot = mkIf cfg.snapshotTimer.enable {
      description = "Timer for the TCTOS container snapshot";
      wantedBy = [ "timers.target" ];
      timerConfig = {
        OnCalendar = cfg.snapshotTimer.onCalendar;
        Persistent = true;
      };
    };
  };
}
