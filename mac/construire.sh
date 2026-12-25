#!/bin/bash
# Construit "Foad Classe.app" (Intel et Apple Silicon) et son image disque. A lancer sur un Mac avec les outils Xcode.
set -euo pipefail
cd "$(dirname "$0")"; rm -rf sortie; A="sortie/Foad Classe.app"; mkdir -p "$A/Contents/MacOS" "$A/Contents/Resources"
V=$(sed -n 's/^let versionApp = "\(.*\)"/\1/p' main.swift)
for a in arm64 x86_64; do swiftc -O -target $a-apple-macos13.0 main.swift -o "sortie/$a"; done
lipo -create sortie/arm64 sortie/x86_64 -output "$A/Contents/MacOS/FoadClasse"; rm sortie/arm64 sortie/x86_64
I=sortie/FoadClasse.iconset; mkdir -p $I
for t in 16 32 128 256 512; do sips -z $t $t ../assets/logo.png --out $I/icon_${t}x$t.png >/dev/null; sips -z $((t*2)) $((t*2)) ../assets/logo.png --out $I/icon_${t}x$t@2x.png >/dev/null; done
iconutil -c icns $I -o "$A/Contents/Resources/FoadClasse.icns"; rm -rf $I
cat > "$A/Contents/Info.plist" <<P
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>Foad Classe</string><key>CFBundleDisplayName</key><string>Foad Classe</string>
<key>CFBundleIdentifier</key><string>ci.edu.ujlg.foad.classe</string><key>CFBundleExecutable</key><string>FoadClasse</string>
<key>CFBundleIconFile</key><string>FoadClasse</string><key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>$V</string><key>CFBundleVersion</key><string>$V</string>
<key>LSMinimumSystemVersion</key><string>13.0</string><key>LSUIElement</key><true/><key>CFBundleDevelopmentRegion</key><string>fr</string>
<key>NSHumanReadableCopyright</key><string>© 2026 Armando ANZAN. Licence MIT.</string>
</dict></plist>
P
codesign --force -s - "$A"          # signature locale : pas de compte developpeur Apple
mkdir sortie/dmg; cp -R "$A" sortie/dmg/; ln -s /Applications sortie/dmg/Applications; cp Lisez-moi.txt sortie/dmg/
hdiutil create -quiet -volname "Foad Classe" -srcfolder sortie/dmg -format UDZO "sortie/FoadClasse_Mac.dmg"; rm -rf sortie/dmg
echo "OK : Foad Classe $V"; lipo -info "$A/Contents/MacOS/FoadClasse"
