{ lib
, dotnetCorePackages
, buildDotnetModule
}:

buildDotnetModule rec {
  pname = "tctos";
  version = "0.1.0";

  src = lib.cleanSourceWith {
    src = ../.;
    filter = path: type:
      !(builtins.elem (baseNameOf path) [ "bin" "obj" ".git" ".idea" ]);
  };

  projectFile = [
    "TCTOS.Daemon/TCTOS.Daemon.csproj"
    "TCTOS.Components.Shutdown/TCTOS.Components.Shutdown.csproj"
    "TCTOS.Components.Snapshot/TCTOS.Components.Snapshot.csproj"
  ];
  executables = [
    "tctosd"
    "TCTOS.Components.Shutdown"
    "TCTOS.Components.Snapshot"
  ];

  dotnet-sdk = dotnetCorePackages.sdk_10_0;
  dotnet-runtime = dotnetCorePackages.runtime_10_0;

  nugetDeps = ./deps.json;

  meta = {
    description = "Daemon for The ConTainer Operating System";
    mainProgram = "tctosd";
    platforms = lib.platforms.linux;
  };
}
