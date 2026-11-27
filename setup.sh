#!/usr/bin/env bash
# Political Shift - setup of the two Asset Store packages.
#
# The voters' bodies and props and some school furniture come from two free Unity Asset Store
# packages, which we may not publish. This script takes the packages you downloaded with your
# own Unity account and puts their files where the project expects them, with their original
# GUIDs, so the scenes and prefabs find them. It changes nothing but Assets/External, which Git
# ignores, and can run again at any time.
#
#   ./setup.sh                       find the packages in Unity's Asset Store cache
#   ./setup.sh <file.unitypackage>   use these files instead (one or both packages)
#   ./setup.sh --check               only check what is in Assets/External
#
# Runs on Linux and macOS (bash 3.2 or newer, tar, awk). On Windows use Git Bash or WSL.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LIST="$ROOT/Setup/external-assets.tsv"
OVERRIDES="$ROOT/Setup/overrides"
PROJECT_FILES="$ROOT/Setup/project"
UNITY_VERSION="6000.3.28f1"

CAPSULE_NAME="Default Capsule - GameDev Essential Kit (Free Edition) by AssetHunts!"
CAPSULE_URL="https://assetstore.unity.com/packages/3d/characters/default-capsule-gamedev-essential-kit-free-edition-307339"
CAPSULE_FILE="Default Capsule GameDev Essential Kit Free Edition.unitypackage"
SCHOOL_NAME="School assets by A.R.S|T."
SCHOOL_URL="https://assetstore.unity.com/packages/3d/environments/school-assets-146253"
SCHOOL_FILE="School assets.unitypackage"

CHECK_ONLY=0
GIVEN=()
for arg in "$@"; do
    case "$arg" in
        --check) CHECK_ONLY=1 ;;
        -h|--help) sed -n '2,15p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        *) GIVEN+=("$arg") ;;
    esac
done

say() { printf '%s\n' "$*"; }
fail() { printf 'ERROR: %s\n' "$*" >&2; exit 1; }

[ -f "$LIST" ] || fail "$LIST is missing - run this script from a full clone of the repository."
cd "$ROOT"

if command -v sha256sum >/dev/null 2>&1; then
    sha256() { sha256sum "$1" | awk '{print $1}'; }
elif command -v shasum >/dev/null 2>&1; then
    sha256() { shasum -a 256 "$1" | awk '{print $1}'; }
else
    fail "neither sha256sum nor shasum found."
fi

# The AssetOrigin block Unity adds to the .meta of every file it imports from the Asset Store.
origin_value() { awk -F'\t' -v p="$1" -v n="$2" '$1 == "origin" && $2 == p { print $n }' "$LIST"; }
fold() {
    awk -v key="$1" -v val="$2" 'BEGIN {
        n = split(val, w, / /); line = "  " key ": " w[1]
        for (i = 2; i <= n; i++) { if (length(line) > 80) { print line; line = "    " w[i] } else line = line " " w[i] }
        print line }'
}
write_origin() { # package, package path
    printf 'AssetOrigin:\n  serializedVersion: 1\n  productId: %s\n' "$(origin_value "$1" 3)"
    fold packageName "$(origin_value "$1" 6)"
    printf '  packageVersion: %s\n' "$(origin_value "$1" 4)"
    fold assetPath "$2"
    printf '  uploadId: %s\n' "$(origin_value "$1" 5)"
}

# Without Setup/overrides the files we changed stay as the package has them (see Setup/README.md).
original() { [ "$1" = "override" ] && [ ! -f "$OVERRIDES/$2" ]; }

# Checks every file of the list; prints what is missing or different. False if anything is.
verify() {
    local problems=0 kind pkg guid mode sum path problem
    while IFS=$'\t' read -r kind pkg guid mode sum path; do
        [ "$kind" = "file" ] || continue
        problem=""
        if [ "$mode" = "dir" ]; then
            [ -d "$path" ] || problem="missing folder"
        elif [ ! -f "$path" ]; then
            problem="missing"
        elif original "$mode" "$path"; then
            : # the package's own file - nothing of ours to compare it with
        elif [ "$(sha256 "$path")" != "$sum" ]; then
            problem="different"
        fi
        if [ -n "$problem" ]; then
            problems=$((problems + 1))
            [ "$problems" -le 10 ] && say "  $problem: $path"
        fi
    done < "$LIST"
    [ "$problems" -le 10 ] || say "  ... and $((problems - 10)) more"
    [ "$problems" -eq 0 ]
}

total_files=$(awk -F'\t' '$1 == "file" && $4 != "dir"' "$LIST" | wc -l | tr -d ' ')

if [ "$CHECK_ONLY" = 1 ]; then
    if verify; then say "All $total_files files of the Asset Store packages are in place."; exit 0; fi
    fail "Assets/External is incomplete - run ./setup.sh to set it up."
fi

# Imported the usual way, the packages land in Assets/AssetHunts! and Assets/school - with the same
# GUIDs as the copies this script makes. Unity can't have both.
for stray in "Assets/AssetHunts!" "Assets/school"; do
    if [ -e "$stray" ]; then
        fail "\"$stray\" exists - the package was imported into Unity directly. Delete it (and its .meta) or move it into Assets/External in the Unity editor, then run this script again."
    fi
done

# 1. Find the packages: given on the command line, or in Unity's Asset Store cache.
marker() { awk -F'\t' -v p="$1" '$1 == "file" && $2 == p && $3 != "-" { print $3; exit }' "$LIST"; }
CAPSULE_MARKER="$(marker capsule)"
SCHOOL_MARKER="$(marker school)"
holds() { tar -tzf "$1" 2>/dev/null | grep "$2/" >/dev/null; }

CAPSULE_PKG=""
SCHOOL_PKG=""
for given in ${GIVEN[@]+"${GIVEN[@]}"}; do
    [ -f "$given" ] || fail "\"$given\" is not a file."
    if holds "$given" "$CAPSULE_MARKER"; then CAPSULE_PKG="$given"
    elif holds "$given" "$SCHOOL_MARKER"; then SCHOOL_PKG="$given"
    else fail "\"$given\" is neither of the two packages (or another version of them)."; fi
done

CACHES=("$HOME/.local/share/unity3d/Asset Store-5.x" "$HOME/Library/Unity/Asset Store-5.x")
if [ -n "${APPDATA:-}" ]; then # Git Bash on Windows
    appdata="$APPDATA"
    command -v cygpath >/dev/null 2>&1 && appdata="$(cygpath -u "$APPDATA")"
    CACHES+=("$appdata/Unity/Asset Store-5.x")
fi
find_in_cache() {
    local cache found
    for cache in "${CACHES[@]}"; do
        [ -d "$cache" ] || continue
        found="$(find "$cache" -type f -name "$1" -print -quit 2>/dev/null || true)"
        [ -n "$found" ] && { printf '%s\n' "$found"; return 0; }
    done
    return 0
}
[ -n "$CAPSULE_PKG" ] || CAPSULE_PKG="$(find_in_cache "$CAPSULE_FILE")"
[ -n "$SCHOOL_PKG" ] || SCHOOL_PKG="$(find_in_cache "$SCHOOL_FILE")"

if [ -z "$CAPSULE_PKG" ] || [ -z "$SCHOOL_PKG" ]; then
    say "This project needs two free packages from the Unity Asset Store, which we may not publish:"
    say ""
    [ -n "$CAPSULE_PKG" ] && mark="found  " || mark="MISSING"
    say "  [$mark] $CAPSULE_NAME"
    say "            $CAPSULE_URL"
    [ -n "$SCHOOL_PKG" ] && mark="found  " || mark="MISSING"
    say "  [$mark] $SCHOOL_NAME"
    say "            $SCHOOL_URL"
    say ""
    say "To get them:"
    say "  1. Open each link, sign in with your Unity account and click \"Add to My Assets\" (both are free)."
    say "  2. In Unity (any project), open Window > Package Manager > My Assets, select each package and"
    say "     click \"Download\". Don't import them - this script puts the files in place."
    say "  3. Run ./setup.sh again. It looks in Unity's download cache:"
    for cache in "${CACHES[@]}"; do say "       $cache"; done
    say "     or give it the files: ./setup.sh \"/path/to/$CAPSULE_FILE\" \"/path/to/$SCHOOL_FILE\""
    exit 1
fi
holds "$CAPSULE_PKG" "$CAPSULE_MARKER" || fail "\"$CAPSULE_PKG\" is not the expected version of the capsule kit."
holds "$SCHOOL_PKG" "$SCHOOL_MARKER" || fail "\"$SCHOOL_PKG\" is not the expected version of the school assets."
say "Capsule kit:   $CAPSULE_PKG"
say "School assets: $SCHOOL_PKG"

# 2. Unpack them (a .unitypackage is a tar.gz of <guid>/asset, asset.meta and pathname).
WORK="$(mktemp -d "${TMPDIR:-/tmp}/politicalshift-setup.XXXXXX")"
trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/capsule" "$WORK/school"
tar -xzf "$CAPSULE_PKG" -C "$WORK/capsule"
tar -xzf "$SCHOOL_PKG" -C "$WORK/school"

# 3. Every file of the list to its place, as it is in our project.
written=0
unchanged=0
kept_original=0
while IFS=$'\t' read -r kind pkg guid mode sum path; do
    [ "$kind" = "file" ] || continue
    if [ "$mode" = "dir" ]; then mkdir -p "$path"; continue; fi

    src="$WORK/$pkg/$guid"
    tmp="$WORK/next"
    if original "$mode" "$path"; then
        case "$path" in *.meta) mode=meta ;; *) mode=asset ;; esac
        kept_original=$((kept_original + 1))
    fi
    case "$mode" in
        asset) cp "$src/asset" "$tmp" ;;
        asset+lf) tr -d '\r' < "$src/asset" > "$tmp" ;;
        meta) cp "$src/asset.meta" "$tmp" ;;
        meta+origin)
            { cat "$src/asset.meta"; write_origin "$pkg" "$(head -n 1 "$src/pathname" | tr -d '\r')"; } > "$tmp" ;;
        override) cp "$OVERRIDES/$path" "$tmp" ;;
        project) cp "$PROJECT_FILES/$path" "$tmp" ;;
        *) fail "unknown mode \"$mode\" in $LIST" ;;
    esac
    if [ -f "$path" ] && cmp -s "$tmp" "$path"; then unchanged=$((unchanged + 1)); continue; fi
    mkdir -p "$(dirname "$path")"
    mv "$tmp" "$path"
    written=$((written + 1))
done < "$LIST"

# 4. Check everything against the list.
say ""
if verify; then
    say "Done: $total_files files in Assets/External ($written written, $unchanged already in place)."
    [ "$kept_original" -eq 0 ] || say "Without Setup/overrides, $kept_original files keep the package's own settings (the school table and computer look different)."
    say "Open the project in Unity $UNITY_VERSION."
else
    fail "some files don't match the list above - the packages may be another version than the one we used."
fi
