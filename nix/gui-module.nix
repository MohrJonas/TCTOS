{ config, lib, pkgs, ... }:

let
  inherit (lib) mkEnableOption mkIf mkOption types;

  cfg = config.programs.tctos-gui;
in
{
  options.programs.tctos-gui = {
    enable = mkEnableOption "the TCTOS GUI (tctos-gui)";

    package = mkOption {
      type = types.package;
      default = pkgs.callPackage ./gui.nix { };
      defaultText = lib.literalExpression "pkgs.callPackage ./gui.nix { }";
      description = "The TCTOS GUI package providing tctos-gui.";
    };

    extraPackages = mkOption {
      type = types.listOf types.package;
      default = [ ];
      description = "Extra packages added to the system PATH next to tctos-gui.";
    };
  };

  config = mkIf cfg.enable {
    environment.systemPackages = [
      cfg.package
    ] ++ cfg.extraPackages;
  };
}
