#!/bin/bash
# Create a framework-dependent, ad hoc signed local Gallery. No installation or notarization.
# Pass --verify from a graphical macOS session to test launch and automatic capture.
set -euo pipefail

fail() {
  printf '%s\n' "$*" >&2
  exit 1
}

[[ $# == 0 || ( $# == 1 && "${1:-}" == --verify ) ]] || fail 'Usage: scripts/package-macos.sh [--verify]'
[[ "$(uname -s)" == Darwin ]] || fail 'macOS is required.'
case "$(uname -m)" in
  arm64) rid=osx-arm64 ;;
  x86_64) rid=osx-x64 ;;
  *) fail "Unsupported CPU $(uname -m)" ;;
esac

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
output="$root/artifacts"
target="$output/AxisKit Gallery.app"
identifier=local.axiskit.gallery
project="$root/samples/Gallery/Gallery.csproj"

command -v dotnet >/dev/null || fail 'Install the .NET 10 SDK for this CPU.'
/usr/bin/xcrun --find swift >/dev/null || fail 'Install Xcode Command Line Tools for Swift.'
# Finder does not inherit shell startup files. Resolve the runtime used by dotnet.
runtime="$(dotnet --list-runtimes | sed -nE 's@^Microsoft\.NETCore\.App 10\.0\.[0-9]+ \[(.+)/shared/Microsoft\.NETCore\.App\]$@\1@p' | tail -n 1)"
[[ -n "$runtime" && -x "$runtime/dotnet" ]] || fail 'A local .NET 10 runtime is required.'
version="$("$runtime/dotnet" msbuild "$project" -nologo -getProperty:Version)"
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "Expected a numeric major.minor.patch version, got $version."

[[ ! -L "$output" && ! -L "$target" ]] || fail 'Output directory and app must not be symlinks.'
mkdir -p "$output"
if [[ -e "$target" ]]; then
  existing="$(/usr/bin/plutil -extract CFBundleIdentifier raw "$target/Contents/Info.plist" 2>/dev/null || true)"
  [[ "$existing" == "$identifier" ]] || fail "Preserving unrelated app at $target."
fi

stage="$(mktemp -d "$output/.gallery-build.XXXXXX")"
bundle="$stage/AxisKit Gallery.app"
contents="$bundle/Contents"
native="$contents/MacOS"
managed="$contents/Resources/Managed"
installed=false
complete=false
cleanup() {
  if [[ "$complete" == false ]]; then
    if [[ "$installed" == true && -d "$target" ]]; then
      mv "$target" "$stage/failed.app" || return 1
    fi
    if [[ -d "$stage/previous.app" ]]; then
      [[ ! -e "$target" ]] || return 1
      mv "$stage/previous.app" "$target" || return 1
    fi
  fi
  rm -r -- "$stage"
}
trap cleanup EXIT

mkdir -p "$native" "$managed"
"$runtime/dotnet" publish "$project" --configuration Release --runtime "$rid" --self-contained false \
  -p:UseAppHost=true -p:DebugType=None -p:DebugSymbols=false \
  -p:CreateHardLinksForPublishFilesIfPossible=false -p:CreateSymbolicLinksForPublishFilesIfPossible=false \
  --output "$stage/publish" -m:1
[[ -x "$stage/publish/Gallery" ]] || fail 'Missing Gallery app host.'

# Managed DLLs are resources. Sign only the Mach-O copies. Relative links let the host load
# Gallery.dll and let .NET resolve native libraries from the managed assembly directory.
cp -p "$stage/publish/Gallery" "$stage/publish/"*.dylib "$native/"
cp -p "$stage/publish/"*.dll "$stage/publish/"*.json "$managed/"
chmod 644 "$managed/"*
for file in "$managed/"*; do
  ln -s "../Resources/Managed/${file##*/}" "$native/${file##*/}"
done
for library in "$native/"*.dylib; do
  ln -s "../../MacOS/${library##*/}" "$managed/${library##*/}"
  /usr/bin/codesign --force --sign - --timestamp=none "$library"
done

/usr/bin/xcrun swift "$root/scripts/AxisKitIcon.swift" "$stage/AxisKit.iconset"
/usr/bin/iconutil --convert icns --output "$contents/Resources/AxisKit.icns" "$stage/AxisKit.iconset"

plist="$contents/Info.plist"
/usr/bin/plutil -create xml1 "$plist"
set_string() {
  /usr/bin/plutil -insert "$1" -string "$2" "$plist"
}
set_string CFBundleIdentifier "$identifier"
set_string CFBundleName 'AxisKit Gallery'
set_string CFBundleDisplayName 'AxisKit Gallery'
set_string CFBundleExecutable Gallery
set_string CFBundleIconFile AxisKit.icns
set_string CFBundlePackageType APPL
set_string CFBundleInfoDictionaryVersion 6.0
set_string CFBundleDevelopmentRegion zh_CN
set_string CFBundleShortVersionString "$version"
set_string CFBundleVersion "$version"
/usr/bin/plutil -insert NSHighResolutionCapable -bool YES "$plist"
/usr/bin/plutil -insert LSEnvironment -dictionary "$plist"
set_string LSEnvironment.DOTNET_ROOT "$runtime"
/usr/bin/plutil -lint "$plist"
/usr/bin/codesign --force --sign - --timestamp=none "$bundle"
/usr/bin/codesign --verify --deep --strict "$bundle"

if [[ -d "$target" ]]; then
  mv "$target" "$stage/previous.app"
fi
mv "$bundle" "$target"
installed=true
if [[ "${1:-}" == --verify ]]; then
  /usr/bin/open -n -g -W --stderr "$stage/startup.log" "$target" --args --capture "$stage/preview.png" light
  if [[ ! -s "$stage/preview.png" ]]; then
    head -n 20 "$stage/startup.log" >&2
    fail 'Gallery failed to capture its first frame.'
  fi
  /usr/bin/sips -g pixelWidth -g pixelHeight "$stage/preview.png"
  /usr/bin/codesign --verify --deep --strict "$target"
fi
complete=true
printf 'AxisKit Gallery %s (%s)\n%s\nRuntime: %s\n' "$version" "$rid" "$target" "$runtime"
