#!/usr/bin/env bash
set -e
echo "Installing TimeHover for Linux..."
INSTALL_DIR="$HOME/.local/share/timehover"
mkdir -p "$INSTALL_DIR" "$HOME/.local/bin" "$HOME/.local/share/applications"
cp "$(dirname "$0")/timehover.py" "$INSTALL_DIR/timehover.py"
chmod +x "$INSTALL_DIR/timehover.py"
ln -sf "$INSTALL_DIR/timehover.py" "$HOME/.local/bin/timehover"
cat <<DESK > "$HOME/.local/share/applications/timehover.desktop"
[Desktop Entry]
Name=TimeHover
Comment=Persian Calendar, Weather & USDT Desktop Widget
Exec=python3 $INSTALL_DIR/timehover.py
Terminal=false
Type=Application
Categories=Utility;
DESK
echo "Done! Run timehover or launch TimeHover from your Applications menu."
