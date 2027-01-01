<img src="./Website/banner.png"/>

A collection of prefabs, components and tools for VRChat avatars.

- **Documentation:** https://azukitiger.github.io/vrc-prefabs/docs/
- **Install:** add the listing from https://azukitiger.github.io/vrc-prefabs/ to the VRChat Creator Companion, then add **VAP (VRC Azuki Pack)** to a project.

# Development

Run `git config core.hooksPath .githooks` once after cloning, so C# files in the package are formatted on commit.

To format every file, braces included, run `dotnet.exe format style VAP.Runtime.csproj --diagnostics IDE0011 --severity warn`, `dotnet format whitespace VAP.Runtime.csproj`, and the same two with `VAP.Tools.Editor.csproj`. These need the project files Unity makes.

The documentation is in `Docs/docs`. Run `npm install` once, then `npm run dev` in `Docs/` to preview it.

# License

See [LICENSE](LICENSE).
