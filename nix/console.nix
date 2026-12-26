{ lib
, dotnetCorePackages
, buildDotnetModule
}:

buildDotnetModule rec {
  pname = "tccc";
  version = "0.1.0";

  src = lib.cleanSourceWith {
    src = ../.;
    filter = path: type:
      !(builtins.elem (baseNameOf path) [ "bin" "obj" ".git" ".idea" ]);
  };

  projectFile = "TCTOS.Console/TCTOS.Console.csproj";
  executables = [ "tccc" ];

  dotnet-sdk = dotnetCorePackages.sdk_10_0;
  dotnet-runtime = dotnetCorePackages.runtime_10_0;

  nugetDeps = ./console-deps.json;

  meta = {
    description = "Management CLI for The ConTainer Operating System";
    mainProgram = "tccc";
    platforms = lib.platforms.linux;
  };
}
