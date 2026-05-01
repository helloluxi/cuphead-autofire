# Path to Cuphead game directory. Override via env or CLI:
#   CUPHEAD_DIR=/path/to/Cuphead just debug
#   just --set game_dir /path/to/Cuphead debug
game_dir := env_var_or_default("CUPHEAD_DIR", home_dir() / ".steam/steam/steamapps/common/Cuphead")

plugin_name := "CupheadAutoFire"
plugins_dir := game_dir / "BepInEx" / "plugins"
dll_debug   := "plugin/bin/Debug/net46" / plugin_name + ".dll"
dll_release := "plugin/bin/Release/net46" / plugin_name + ".dll"

# Build debug + deploy (logs to /tmp/cuphead_autofire.log)
debug:
    dotnet build plugin/ -c Debug -p:CupheadDir="{{game_dir}}"
    cp "{{dll_debug}}" "{{plugins_dir}}/"
    @echo "Deployed debug build. Log: {{plugins_dir}}/autofire_debug.log"

# Build release + deploy (no logging overhead)
release:
    dotnet build plugin/ -c Release -p:CupheadDir="{{game_dir}}"
    cp "{{dll_release}}" "{{plugins_dir}}/"
    @echo "Deployed release build."

# Remove the plugin from BepInEx/plugins/ so the game runs unmodded
clean:
    rm -f "{{plugins_dir}}/{{plugin_name}}.dll"
    @echo "Plugin removed. Game will run unmodded."

# Package release DLL into a zip for distribution
package:
    dotnet build plugin/ -c Release -p:CupheadDir="{{game_dir}}"
    rm -f "{{plugin_name}}.zip"
    zip -j "{{plugin_name}}.zip" "{{dll_release}}"
    @echo "Created {{plugin_name}}.zip"

# Create a GitHub release and attach the zip
# Usage: just publish v1.0.0
publish tag: package
    gh release create "{{tag}}" "{{plugin_name}}.zip" \
        --title "{{tag}}" \
        --generate-notes
    @echo "Published release {{tag}}"

# Attach zip to an EXISTING GitHub release (if you created it manually)
# Usage: just upload v1.0.0
upload tag: package
    gh release upload "{{tag}}" "{{plugin_name}}.zip" --clobber

# ── One-time setup ────────────────────────────────────────────────────────────

# Download and install BepInEx 5 (Windows x64 build, works under Proton) into game dir.
# After running, add this to Cuphead's Steam launch options:
#   WINEDLLOVERRIDES="winhttp=n,b" %command%
setup-bepinex:
    #!/usr/bin/env bash
    set -euo pipefail
    BIX_VER=5.4.23.2
    URL="https://github.com/BepInEx/BepInEx/releases/download/v${BIX_VER}/BepInEx_win_x64_${BIX_VER}.zip"
    echo "Downloading BepInEx ${BIX_VER}..."
    TMP=$(mktemp -d)
    curl -fL "$URL" -o "$TMP/bepinex.zip"
    echo "Extracting to {{game_dir}} ..."
    unzip -o "$TMP/bepinex.zip" -d "{{game_dir}}"
    rm -rf "$TMP"
    mkdir -p "{{plugins_dir}}"
    echo "Done. Steam launch option: WINEDLLOVERRIDES=\"winhttp=n,b\" %command%"
