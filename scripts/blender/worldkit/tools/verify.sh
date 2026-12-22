C=~/GridroamArtTest
/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath "$C" -executeMethod OurWorld.Editor.WorldKitSceneSwap.VerifyBounds -logFile "$C/Logs/wkb.log"; echo exit $?
grep -E "error CS|^\[WKB\]|Shader error|Shader warning" "$C/Logs/wkb.log" | sort -u
