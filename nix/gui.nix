{ lib
, dotnetCorePackages
, buildDotnetModule
, makeDesktopItem
, copyDesktopItems
, fontconfig
, freetype
, libGL
, libICE
, libSM
, libX11
, libXcursor
, libXi
, libXrandr
, libxkbcommon
, wayland
}:

buildDotnetModule rec {
  pname = "tctos-gui";
  version = "0.1.0";

  src = lib.cleanSourceWith {
    src = ../.;
    filter = path: type:
      !(builtins.elem (baseNameOf path) [ "bin" "obj" ".git" ".idea" ]);
  };

  projectFile = "TCTOS.GUI/TCTOS.GUI.csproj";
  executables = [ "tctos-gui" ];

  dotnet-sdk = dotnetCorePackages.sdk_10_0;
  dotnet-runtime = dotnetCorePackages.runtime_10_0;

  nugetDeps = ./gui-deps.json;

  # Avalonia loads windowing, font and GL libraries at runtime via dlopen.
  runtimeDeps = [
    fontconfig
    freetype
    libGL
    libICE
    libSM
    libX11
    libXcursor
    libXi
    libXrandr
    libxkbcommon
    wayland
  ];

  nativeBuildInputs = [ copyDesktopItems ];

  desktopItems = [
    (makeDesktopItem {
      name = "tctos-gui";
      desktopName = "TCTOS";
      comment = "Management GUI for The ConTainer Operating System";
      exec = "tctos-gui";
      icon = "tctos-gui";
      terminal = false;
      categories = [ "System" ];
    })
  ];

  postInstall = ''
    install -Dm644 ${../TCTOS.GUI/Assets/tctos-gui.svg} \
      $out/share/icons/hicolor/scalable/apps/tctos-gui.svg
  '';

  meta = {
    description = "Management GUI for The ConTainer Operating System";
    mainProgram = "tctos-gui";
    platforms = lib.platforms.linux;
  };
}
