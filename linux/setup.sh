#!/usr/bin/env bash
# Occular Mutation setup for Linux. Run it from the folder you extracted it to:  bash setup.sh
#
# Installs the mod into the Linux version of Caves of Qud from Steam and turns on Qud's "Allow scripting mods" option,
# which the mod needs. Speech goes through the Prism library in the mod's Native folder. It speaks through Orca 49 or
# later, through Linda, which answers programs the way Orca does, and otherwise through Speech Dispatcher.
set -euo pipefail

app_id=333640
here=$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)
source_dir="$here/OccularMutation"
mod_rel="CoQ_Data/StreamingAssets/Mods/OccularMutation"

usage() {
    cat <<'EOF'
Usage: bash setup.sh [--game-dir DIR] [--uninstall] [--no-speech-test]

  --game-dir DIR     the Caves of Qud folder, the one that contains CoQ.x86_64
                     (default: found in your Steam libraries)
  --uninstall        remove Occular Mutation from the game; Qud's options are left as they are
  --no-speech-test   don't send a test sentence to your screen reader at the end
EOF
}

say() { printf '%s\n' "$*"; }
die() { printf 'Setup stopped: %s\n' "$*" >&2; exit 1; }

game_dir='' uninstall=0 speech_test=1
while [ $# -gt 0 ]; do
    case $1 in
        --game-dir) [ $# -ge 2 ] || die "--game-dir needs a folder."; game_dir=$2; shift 2 ;;
        --game-dir=*) game_dir=${1#*=}; shift ;;
        --uninstall) uninstall=1; shift ;;
        --no-speech-test) speech_test=0; shift ;;
        -h|--help) usage; exit 0 ;;
        *) usage >&2; die "unknown option $1" ;;
    esac
done

# Steam folders, the Flatpak version last. Each line: the Steam folder, then whether it is the Flatpak.
steam_roots() {
    local root
    for root in "$HOME/.local/share/Steam" "$HOME/.steam/steam" "$HOME/.steam/root" "$HOME/.steam/debian-installation"; do
        if [ -d "$root/steamapps" ]; then printf '%s\t0\n' "$(readlink -f -- "$root")"; fi
    done
    for root in "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam" "$HOME/.var/app/com.valvesoftware.Steam/data/Steam"; do
        if [ -d "$root/steamapps" ]; then printf '%s\t1\n' "$(readlink -f -- "$root")"; fi
    done
}

# Every game folder Steam lists for Caves of Qud. Each line: the folder, then whether that Steam is the Flatpak.
find_games() {
    local root flatpak library vdf manifest name
    while IFS=$'\t' read -r root flatpak; do
        vdf="$root/steamapps/libraryfolders.vdf"
        # Every test is an if, so that a library without the game doesn't end the script under set -e and pipefail.
        {
            printf '%s\n' "$root"
            if [ -f "$vdf" ]; then sed -n 's/^[[:space:]]*"path"[[:space:]]*"\(.*\)"[[:space:]]*$/\1/p' "$vdf" | sed 's/\\\\/\\/g'; fi
        } | while IFS= read -r library; do
            manifest="$library/steamapps/appmanifest_$app_id.acf"
            if [ ! -f "$manifest" ]; then continue; fi
            name=$(sed -n 's/^[[:space:]]*"installdir"[[:space:]]*"\(.*\)"[[:space:]]*$/\1/p' "$manifest" | head -n 1) || true
            case $name in ''|*/*|.|..) continue ;; esac
            if [ -d "$library/steamapps/common/$name" ]; then
                printf '%s\t%s\n' "$(readlink -f -- "$library/steamapps/common/$name")" "$flatpak"
            fi
        done
    done < <(steam_roots) | awk -F '\t' '!seen[$1]++'
}

flatpak=0
if [ -z "$game_dir" ]; then
    found=$(find_games) || true
    [ -n "$found" ] || die "Caves of Qud wasn't found in your Steam libraries. Install it in Steam, or give its folder with --game-dir."
    count=$(printf '%s\n' "$found" | wc -l)
    game_dir=$(printf '%s\n' "$found" | head -n 1 | cut -f 1)
    flatpak=$(printf '%s\n' "$found" | head -n 1 | cut -f 2)
    if [ "$count" -gt 1 ]; then
        say "Caves of Qud is in $count Steam libraries. Using $game_dir. To choose another, run setup again with --game-dir and one of these:"
        printf '%s\n' "$found" | cut -f 1 | sed 's/^/  /'
    fi
else
    game_dir=$(readlink -f -- "$game_dir") || die "the folder $game_dir doesn't exist."
    case $game_dir in "$HOME/.var/app/com.valvesoftware.Steam/"*) flatpak=1 ;; esac
fi

if [ ! -f "$game_dir/CoQ.x86_64" ]; then
    if [ -f "$game_dir/CoQ.exe" ]; then
        die "Steam installed the Windows version of Caves of Qud in $game_dir, which runs through Proton. Occular Mutation needs the Linux version. In Steam, open the game's Properties, choose Compatibility, and turn off \"Force the use of a specific Steam Play compatibility tool\". Steam then downloads the Linux version. Run this setup again when it has finished."
    fi
    die "$game_dir doesn't contain CoQ.x86_64, the Linux version of Caves of Qud. Give the right folder with --game-dir."
fi
[ -d "$game_dir/CoQ_Data/StreamingAssets" ] || die "$game_dir/CoQ_Data/StreamingAssets is missing. Ask Steam to verify the game's files, then run setup again."

if pgrep -f 'CoQ\.x86_64' >/dev/null 2>&1; then
    die "Caves of Qud is running. Close it, then run setup again."
fi

target="$game_dir/$mod_rel"
case $target in "$game_dir/CoQ_Data/StreamingAssets/Mods/OccularMutation") ;; *) die "unexpected install folder $target" ;; esac
if [ -L "$target" ] || [ -L "$game_dir/CoQ_Data/StreamingAssets/Mods" ]; then
    die "$target is a symbolic link. Remove it by hand first."
fi

# Up to version 0.7.5 the mod was called Qud Access. Its ID differs, so Qud would load a copy under that name as a second mod.
former="$game_dir/CoQ_Data/StreamingAssets/Mods/QudAccess"
is_former_copy() {
    [ -d "$1" ] && [ ! -L "$1" ] && grep -q '"ID"[[:space:]]*:[[:space:]]*"QudAccess"' "$1/manifest.json" 2>/dev/null
}
remove_former_copy() {
    if is_former_copy "$former"; then
        rm -rf -- "$former"
        say "Removed Qud Access, the earlier name of this mod, from the game folder."
    fi
}

if [ "$uninstall" = 1 ]; then
    if [ -d "$target" ] || is_former_copy "$former"; then
        rm -rf -- "$target"
        remove_former_copy
        say "Occular Mutation is removed from $game_dir. Qud's Allow scripting mods option was left as it was."
    else
        say "Occular Mutation isn't installed in $game_dir. Nothing was changed."
    fi
    exit 0
fi

[ -f "$source_dir/manifest.json" ] && [ -f "$source_dir/Native/libprism.so" ] ||
    die "the OccularMutation folder with the mod's files isn't next to setup.sh. Extract the whole download, then run setup.sh from there."
version=$(sed -n 's/.*"Version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$source_dir/manifest.json" | head -n 1) || true

# The new copy is put beside the old one first, so that an interrupted setup leaves a working game.
mkdir -p -- "$game_dir/CoQ_Data/StreamingAssets/Mods"
staging="$target.new.$$"
old="$target.old.$$"
trap 'rm -rf -- "$staging"' EXIT
cp -R -- "$source_dir" "$staging"
if [ -d "$target" ]; then mv -- "$target" "$old"; fi
mv -- "$staging" "$target"
trap - EXIT
rm -rf -- "$old"
say "Installed Occular Mutation $version into $target."
remove_former_copy

# Unity keeps Qud's options in ~/.config, inside the Flatpak's own folder for the Flatpak version of Steam.
if [ "$flatpak" = 1 ]; then
    data="$HOME/.var/app/com.valvesoftware.Steam/config/unity3d/Freehold Games/CavesOfQud"
else
    data="${XDG_CONFIG_HOME:-$HOME/.config}/unity3d/Freehold Games/CavesOfQud"
fi
options="$data/Local/PlayerOptions.json"
mkdir -p -- "$data/Local"
if command -v python3 >/dev/null 2>&1; then
    python3 -I - "$options" <<'EOF'
import json, os, shutil, sys
path = sys.argv[1]
values = {}
if os.path.exists(path):
    try:
        with open(path, encoding="utf-8-sig") as file:
            loaded = json.load(file)
        if isinstance(loaded, dict):
            values = loaded
    except (OSError, ValueError):
        pass
if values.get("OptionAllowCSMods") == "Yes" and values.get("OptionEnableMods", "Yes") == "Yes":
    print("Allow scripting mods was already on.")
    sys.exit(0)
backup = path + ".before-occularmutation"
if os.path.exists(path) and not os.path.exists(backup):
    shutil.copy2(path, backup)
values["OptionEnableMods"] = "Yes"
values["OptionAllowCSMods"] = "Yes"
# The same layout Qud writes: one option per line.
text = "{\n" + ",\n".join(json.dumps(k, ensure_ascii=False) + ":" + json.dumps(v, ensure_ascii=False) for k, v in values.items()) + "\n}"
temporary = path + ".tmp"
with open(temporary, "w", encoding="utf-8") as file:
    file.write(text)
os.replace(temporary, path)
print("Turned on Allow scripting mods in " + path + ".")
EOF
elif [ ! -s "$options" ]; then
    printf '{\n"OptionEnableMods":"Yes",\n"OptionAllowCSMods":"Yes"\n}' > "$options"
    say "Turned on Allow scripting mods in $options."
elif grep -q '"OptionAllowCSMods"[[:space:]]*:[[:space:]]*"Yes"' "$options"; then
    say "Allow scripting mods was already on."
else
    die "Python 3 is needed to change $options without losing your other options. Install python3, then run setup again."
fi

# A copy in the player's own Mods folders under the former name would load as a second mod.
for copy in "$data/Mods/QudAccess" "$data/Local/Mods/QudAccess"; do
    if [ -d "$copy" ]; then
        say "Delete $copy, an old copy of Qud Access, the earlier name of this mod. While it's there, the game loads it as well and speaks everything twice."
    fi
done

# What will speak. Prism picks the first of these that works when the game starts.
lib="$target/Native/libprism.so"
reader=''
if command -v gdbus >/dev/null 2>&1; then
    for name in org.gnome.Orca1.Service org.gnome.Orca.Service; do
        if gdbus call --session --dest org.freedesktop.DBus --object-path /org/freedesktop/DBus \
            --method org.freedesktop.DBus.NameHasOwner "$name" 2>/dev/null | grep -q true; then reader=$name; break; fi
    done
fi
glibc=$(getconf GNU_LIBC_VERSION 2>/dev/null | awk '{print $2}') || true
if [ -n "$glibc" ] && [ "$(printf '%s\n2.34\n' "$glibc" | sort -V | head -n 1)" != 2.34 ]; then
    say "Warning: this system has glibc $glibc. The speech library needs 2.34 or later, so the mod will be silent here."
fi
if [ -n "$reader" ]; then
    say "A screen reader is answering speech requests: Orca or Linda. Occular Mutation will speak through it."
elif ldconfig -p 2>/dev/null | grep -q 'libspeechd\.so\.2'; then
    say "No Orca or Linda answered right now. Start one before the game, or Occular Mutation speaks through Speech Dispatcher instead."
else
    say "No Orca or Linda answered right now, and Speech Dispatcher isn't installed. Start Orca 49 or later, or Linda, before you start the game."
fi

if [ "$speech_test" = 1 ] && command -v python3 >/dev/null 2>&1; then
    python3 -I - "$lib" <<'EOF' || true
import ctypes, sys, time
class Config(ctypes.Structure):
    _fields_ = [("version", ctypes.c_uint8), ("registry", ctypes.c_void_p), ("callback", ctypes.c_void_p),
                ("userdata", ctypes.c_void_p), ("poll", ctypes.c_uint32), ("debounce", ctypes.c_uint32),
                ("backoff", ctypes.c_uint32), ("power", ctypes.c_bool), ("baseline", ctypes.c_void_p)]
try:
    prism = ctypes.CDLL(sys.argv[1])
except OSError as error:
    print("The speech library couldn't be loaded, so the mod will be silent: " + str(error))
    sys.exit(0)
prism.prism_config_init.restype = Config
prism.prism_init.restype = ctypes.c_void_p
prism.prism_init.argtypes = [ctypes.POINTER(Config)]
prism.prism_registry_create_best.restype = ctypes.c_void_p
prism.prism_registry_create_best.argtypes = [ctypes.c_void_p]
prism.prism_backend_initialize.argtypes = [ctypes.c_void_p]
prism.prism_backend_name.restype = ctypes.c_char_p
prism.prism_backend_name.argtypes = [ctypes.c_void_p]
prism.prism_backend_output.argtypes = [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_bool]
prism.prism_backend_free.argtypes = [ctypes.c_void_p]
prism.prism_shutdown.argtypes = [ctypes.c_void_p]
config = prism.prism_config_init()
context = prism.prism_init(ctypes.byref(config))
backend = prism.prism_registry_create_best(context) if context else None
if not backend:
    print("Speech test: nothing to speak through yet. Start your screen reader before the game.")
    sys.exit(0)
status = prism.prism_backend_initialize(backend)
name = prism.prism_backend_name(backend).decode("utf-8", "replace")
if status in (0, 15) and prism.prism_backend_output(backend, b"Occular Mutation is installed. Live and drink.", False) == 0:
    print("Speech test sent through " + name + '. You should have heard "Occular Mutation is installed. Live and drink."')
    time.sleep(2)
else:
    print("Speech test: " + name + " didn't accept the test sentence.")
prism.prism_backend_free(backend)
prism.prism_shutdown(context)
EOF
fi

say "Done. Start your screen reader, then start Caves of Qud from Steam. The title menu says \"Occular Mutation active\"."
