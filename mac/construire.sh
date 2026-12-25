#!/bin/bash
# Construit "Foad Pen.app" (Intel et Apple Silicon), son image disque et l'archive de mise a jour. A lancer sur un Mac avec les outils Xcode.
set -euo pipefail
cd "$(dirname "$0")"; rm -rf sortie; A="sortie/Foad Pen.app"; R="$A/Contents/Resources"; mkdir -p "$A/Contents/MacOS" "$R"
V=${VERSION:-$(sed -n 's/^let versionApp = "\([^"]*\)".*/\1/p' Version.swift)}
mkdir sortie/src; cp *.swift sortie/src/; sed -i '' "s/versionApp = \"[^\"]*\"/versionApp = \"$V\"/" sortie/src/Version.swift
for a in arm64 x86_64; do swiftc -O -target $a-apple-macos13.0 sortie/src/*.swift -o "sortie/$a"; done
lipo -create sortie/arm64 sortie/x86_64 -output "$A/Contents/MacOS/FoadPen"; rm -rf sortie/arm64 sortie/x86_64 sortie/src
python3 ressources.py "$R"; cp -R editeur "$R/editeur"
I=sortie/FoadPen.iconset; mkdir -p $I
for t in 16 32 128 256 512; do sips -z $t $t ../assets/logo.png --out $I/icon_${t}x$t.png >/dev/null; sips -z $((t*2)) $((t*2)) ../assets/logo.png --out $I/icon_${t}x$t@2x.png >/dev/null; done
iconutil -c icns $I -o "$R/FoadPen.icns"; rm -rf $I
cat > "$A/Contents/Info.plist" <<P
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>Foad Pen</string><key>CFBundleDisplayName</key><string>Foad Pen</string>
<key>CFBundleIdentifier</key><string>ci.edu.ujlg.foad.pen</string><key>CFBundleExecutable</key><string>FoadPen</string>
<key>CFBundleIconFile</key><string>FoadPen</string><key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>$V</string><key>CFBundleVersion</key><string>$V</string>
<key>LSMinimumSystemVersion</key><string>13.0</string><key>LSUIElement</key><true/><key>CFBundleDevelopmentRegion</key><string>fr</string>
<key>NSHighResolutionCapable</key><true/>
<key>NSDesktopFolderUsageDescription</key><string>Foad Pen range vos captures, vos cours et vos schémas dans le dossier « Foad Pen » du Bureau.</string>
<key>NSHumanReadableCopyright</key><string>© 2026 Armando ANZAN. Licence MIT.</string>
<key>UTExportedTypeDeclarations</key><array><dict><key>UTTypeIdentifier</key><string>ci.edu.ujlg.foad.pen.cours</string><key>UTTypeDescription</key><string>Cours Foad Pen</string><key>UTTypeConformsTo</key><array><string>public.data</string></array><key>UTTypeTagSpecification</key><dict><key>public.filename-extension</key><array><string>foadpen</string></array></dict></dict></array>
<key>CFBundleDocumentTypes</key><array><dict><key>CFBundleTypeName</key><string>Cours Foad Pen</string><key>CFBundleTypeRole</key><string>Editor</string><key>LSItemContentTypes</key><array><string>ci.edu.ujlg.foad.pen.cours</string></array></dict></array>
</dict></plist>
P
codesign --force -s - "$A"          # signature locale : pas de compte developpeur Apple
(cd sortie && ditto -c -k --keepParent "Foad Pen.app" FoadPen_Mac.zip)
mkdir sortie/dmg; cp -R "$A" sortie/dmg/; ln -s /Applications sortie/dmg/Applications; cp Lisez-moi.txt sortie/dmg/
hdiutil create -quiet -volname "Foad Pen" -srcfolder sortie/dmg -format UDZO "sortie/FoadPen_Mac.dmg"; rm -rf sortie/dmg
echo "OK : Foad Pen $V"; lipo -info "$A/Contents/MacOS/FoadPen"
