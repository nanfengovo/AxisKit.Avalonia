#!/usr/bin/env bash
# Test the public NuGet surface in isolated SDK 8 and SDK 10 consumer projects.
set -euo pipefail
export DOTNET_NOLOGO=true

mode="${1:-packages}"
case "$mode" in
  packages|link|trim|aot) ;;
  *) echo 'Usage: scripts/compatibility/run.sh [packages|link|trim|aot]' >&2; exit 2 ;;
esac

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/axiskit-compat.XXXXXX")"
trap 'rm -rf -- "$scratch"' EXIT
feed="$scratch/feed"
mkdir "$feed"

select_sdk() {
  local major="$1" folder="$2" sdk
  sdk="$(dotnet --list-sdks | awk -v prefix="^${major}[.]0[.][0-9]+$" '$1 ~ prefix { result=$1 } END {print result}')"
  if [[ -z "$sdk" ]]; then
    echo "Missing .NET $major SDK" >&2
    exit 1
  fi
  printf '{"sdk":{"version":"%s","rollForward":"disable"}}\n' "$sdk" > "$folder/global.json"
}

# Exercise the linker locally without downloading a self-contained runtime pack. This leaves
# only the installed shared framework untouched. Every DLL in the consumer's output is linked.
link_packages() (
  local major="$1" linker runtime file kind output assembly
  local -a actions roots
  linker="$(dotnet msbuild -getProperty:ILLinkTasksAssembly)"
  runtime="$(dotnet --list-runtimes | awk -v prefix="^${major}[.]0[.][0-9]+$" '
    $1 == "Microsoft.NETCore.App" && $2 ~ prefix {
      path=substr($0, index($0, "[")+1)
      sub(/]$/, "", path)
      result=path "/" $2
    }
    END {print result}')"
  [[ -n "$runtime" && -f "$linker" ]] || { echo 'Missing .NET runtime or ILLink' >&2; exit 1; }
  cd "bin/Release/$ProbeFramework"
  for file in "$runtime"/*.dll; do
    assembly="${file##*/}"
    actions+=(--action skip "${assembly%.dll}")
  done
  # Match the .NET 8 SDK's Microsoft.NET.ILLink.targets for the shared framework.
  # Its legacy type forwarders reference optional desktop assemblies absent on macOS.
  if [[ "$major" == 8 ]]; then actions+=(--skip-unresolved true); fi
  for kind in entrypoint libraries; do
    output="$work/linked-$kind"
    roots=(-a CompatibilityProbe.dll entrypoint)
    if [[ "$kind" == libraries ]]; then
      roots+=(-a AxisKit.Core.dll all -a AxisKit.Avalonia.dll all -a AxisKit.Hosting.dll all)
    fi
    echo "ILLink $kind"
    dotnet "$(dirname "$linker")/illink.dll" "${roots[@]}" -d . -d "$runtime" \
      --warnaserror+ --singlewarn- --action link --trim-mode link "${actions[@]}" -out "$output"
    cp CompatibilityProbe.{deps.json,runtimeconfig.json} "$output/"
    dotnet "$output/CompatibilityProbe.dll"
  done
)

select_sdk 10 "$scratch"
cd "$scratch"
export ProbeVersion="$(dotnet msbuild "$root/src/AxisKit.Core" -getProperty:Version)"
export AvaloniaVersion="$(dotnet msbuild "$root/src/AxisKit.Avalonia" -getProperty:AvaloniaVersion)"
for name in AxisKit.Core AxisKit.Avalonia AxisKit.Hosting; do
  dotnet pack "$root/src/$name" --configuration Release --artifacts-path "$scratch/build" --output "$feed"
  for target in net8.0 net10.0; do
    unzip -p "$feed/$name.$ProbeVersion.nupkg" "lib/$target/$name.dll" > /dev/null
  done
done

# Give consumers their own package directory. The source mapping prevents previously cached
# packages with the same version from shadowing the packages just built.
cache_location="$(dotnet nuget locals global-packages --list)"
export ProbeCache="${cache_location#*: }"
export ProbeFeed="$feed"
export NUGET_PACKAGES="$scratch/packages"
cat > "$scratch/NuGet.Config" <<'XML'
<configuration>
  <packageSources>
    <clear/>
    <add key="local" value="%ProbeFeed%"/>
    <add key="cache" value="%ProbeCache%"/>
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json"/>
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="AxisKit.*"/></packageSource>
    <packageSource key="cache"><package pattern="*"/></packageSource>
    <packageSource key="nuget.org"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
XML

for major in 8 10; do
  work="$scratch/sdk$major"
  mkdir "$work"
  select_sdk "$major" "$work"
  cp "$root/scripts/compatibility/"{CompatibilityProbe.csproj,Program.cs,ProbeApp.axaml} "$work/"
  cd "$work"
  export ProbeFramework="net$major.0"
  echo "Testing $ProbeFramework with SDK $(dotnet --version)"
  dotnet run --configuration Release
  if [[ "$mode" == link ]]; then
    link_packages "$major"
  elif [[ "$mode" != packages ]]; then
    rid="$(dotnet msbuild -getProperty:NETCoreSdkRuntimeIdentifier)"
    settings=(-p:PublishTrimmed=true -p:TrimMode=full -p:RootLibraries=true)
    runtime_args=(--trim)
    if [[ "$mode" == aot ]]; then
      # No root override for the native probe. The compiler must discover the actual entry points.
      settings=(-p:PublishAot=true)
      runtime_args=(--native)
    fi
    dotnet publish -c Release -r "$rid" --self-contained true -warnaserror "${settings[@]}" -o "$work/published"
    "$work/published/CompatibilityProbe" "${runtime_args[@]}"
  fi
done
