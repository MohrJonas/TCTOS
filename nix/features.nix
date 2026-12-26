{ lib
, dotnetCorePackages
, buildDotnetModule
}:

let
  repo = ../.;

  src = lib.cleanSourceWith {
    src = repo;
    filter = path: type:
      !(builtins.elem (baseNameOf path) [ "bin" "obj" ".git" ".idea" ]);
  };

  featureDirs = lib.filterAttrs
    (name: type:
      type == "directory"
      && lib.hasPrefix "TCTOS.Features." name
      && builtins.pathExists (repo + "/${name}/descriptor.json"))
    (builtins.readDir repo);

  buildFeature = dir:
    let
      descriptor = builtins.fromJSON (builtins.readFile (repo + "/${dir}/descriptor.json"));
    in
    lib.nameValuePair descriptor.name (buildDotnetModule {
      pname = "tctos-feature-${descriptor.name}";
      version = "0.1.0";

      inherit src;

      projectFile = "${dir}/${dir}.csproj";
      # No executables: features are plain libraries loaded by the daemon.
      executables = [ ];
      # Install straight into $out so the output holds descriptor.json and feature.dll at its root.
      installPath = builtins.placeholder "out";

      dotnet-sdk = dotnetCorePackages.sdk_10_0;
      dotnet-runtime = dotnetCorePackages.runtime_10_0;

      nugetDeps = ./deps.json;

      meta = {
        description = descriptor.description;
        platforms = lib.platforms.linux;
      };
    });
in
builtins.listToAttrs (map buildFeature (builtins.attrNames featureDirs))
