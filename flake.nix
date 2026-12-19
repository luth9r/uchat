{
  description = "uchat - Track C# client-server messaging app";

  inputs = {
    nixpkgs.url = "github:NixOS/nixpkgs/nixos-unstable";
  };

  outputs = { self, nixpkgs }:
    let
      supportedSystems = [ "x86_64-linux" "aarch64-linux" ];
      forAllSystems = nixpkgs.lib.genAttrs supportedSystems;
    in
    {
      devShells = forAllSystems (system:
        let
          pkgs = nixpkgs.legacyPackages.${system};
        in
        {
          default = pkgs.mkShell {
            packages = with pkgs; [
              dotnet-sdk_9
              sqlite
              git
              gitflow
            ];

            LD_LIBRARY_PATH = pkgs.lib.makeLibraryPath (with pkgs; [
              xorg.libX11
              xorg.libICE
              xorg.libSM
              xorg.libXi
              xorg.libXcursor
              xorg.libXext
              xorg.libXrandr
              fontconfig
              freetype
              libGL
              icu
            ]);

            DOTNET_ROOT = "${pkgs.dotnet-sdk_9}/share/dotnet";
            DOTNET_CLI_TELEMETRY_OPTOUT = "1";
            DOTNET_NOLOGO = "1";
            AVALONIA_GLOBAL_SCALE_FACTOR = "1.25";
          };
        });
    };
}
