{
  description = "TCTOS: NixOS modules, daemon and console";

  inputs.nixpkgs.url = "github:NixOS/nixpkgs/nixos-26.11";

  outputs = { self, nixpkgs }:
    let
      systems = [ "x86_64-linux" "aarch64-linux" ];
      forAllSystems = nixpkgs.lib.genAttrs systems;
    in
    {
      nixosModules = {
        tctos = ./nix/module.nix;
        console = ./nix/console-module.nix;
        gui = ./nix/gui-module.nix;
        default = self.nixosModules.tctos;
      };

      packages = forAllSystems (system:
        let
          pkgs = nixpkgs.legacyPackages.${system};
        in
        {
          tctos = pkgs.callPackage ./nix/package.nix { };
          tccc = pkgs.callPackage ./nix/console.nix { };
          tctos-gui = pkgs.callPackage ./nix/gui.nix { };
          default = self.packages.${system}.tctos;
        });
    };
}
