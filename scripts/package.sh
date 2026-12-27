#!/usr/bin/env bash
# Build one zip per platform. Run from anywhere; output lands in artifacts/.
set -euo pipefail

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
dotnet="${DOTNET:-dotnet}"
version="$(tr -d '[:space:]' < "$repo/VERSION")"
configuration="${1:-Release}"
out="$repo/artifacts"
license="$repo/LICENSE"
readme="$repo/docs/README-portable.txt"

[[ -f "$license" ]] || { echo "missing LICENSE" >&2; exit 1; }
[[ -f "$readme" ]] || { echo "missing docs/README-portable.txt" >&2; exit 1; }
command -v zip >/dev/null 2>&1 || { echo "zip is required" >&2; exit 1; }

mkdir -p "$out"

rids=(win-x64 win-arm64 osx-x64 osx-arm64 linux-x64 linux-arm64)
tmp_root="$(mktemp -d "${TMPDIR:-/tmp}/rewind-pack.XXXXXX")"
cleanup() {
  case "$tmp_root" in
    "${TMPDIR:-/tmp}"/rewind-pack.*) rm -rf "$tmp_root" ;;
  esac
}
trap cleanup EXIT

sums="$tmp_root/SHA256SUMS.txt"
: > "$sums"

for rid in "${rids[@]}"; do
  publish_dir="$tmp_root/publish-$rid"
  stage="$tmp_root/stage-$rid"
  mkdir -p "$publish_dir" "$stage"

  "$dotnet" publish "$repo/src/Rewind.Desktop/Rewind.Desktop.csproj" \
    -c "$configuration" -r "$rid" --self-contained true -o "$publish_dir" \
    -p:DebugType=embedded --nologo -v q

  if [[ "$rid" == win-* ]]; then
    exe="rewind.exe"
  else
    exe="rewind"
  fi
  [[ -f "$publish_dir/$exe" ]] || { echo "missing $exe for $rid" >&2; exit 1; }

  cp "$publish_dir/$exe" "$stage/$exe"
  cp "$license" "$stage/LICENSE"
  cp "$readme" "$stage/README-portable.txt"
  if [[ "$exe" == "rewind" ]]; then
    chmod 755 "$stage/rewind"
  fi

  zip_name="rewind-$version-$rid.zip"
  (cd "$stage" && zip -q -X "$tmp_root/$zip_name" "$exe" LICENSE README-portable.txt)

  if command -v sha256sum >/dev/null 2>&1; then
    hash="$(sha256sum "$tmp_root/$zip_name" | awk '{print $1}')"
  else
    hash="$(shasum -a 256 "$tmp_root/$zip_name" | awk '{print $1}')"
  fi
  printf '%s  %s\n' "$hash" "$zip_name" >> "$sums"
done

cp "$tmp_root"/*.zip "$sums" "$out/"
echo "Wrote packages to $out"
