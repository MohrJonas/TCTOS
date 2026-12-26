{ config, lib, pkgs, ... }:

let
  inherit (lib) mkEnableOption mkIf mkOption types;

  cfg = config.programs.tctos-console;
in
{
  options.programs.tctos-console = {
    enable = mkEnableOption "the TCTOS console (tccc)";

    package = mkOption {
      type = types.package;
      default = pkgs.callPackage ./console.nix { };
      defaultText = lib.literalExpression "pkgs.callPackage ./console.nix { }";
      description = "The TCTOS console package providing tccc.";
    };

    extraPackages = mkOption {
      type = types.listOf types.package;
      default = [ ];
      description = "Extra packages added to the system PATH next to tccc.";
    };
  };
  
  config = mkIf cfg.enable {
    environment.systemPackages = [
      cfg.package
      config.virtualisation.incus.package
      pkgs.bat
    ] ++ cfg.extraPackages;
  };
}
