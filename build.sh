#!/bin/sh
set -eu
cd "$(dirname "$0")"
mkdir -p .ref dist
if [ ! -f .ref/Fiddler.exe ]; then
  curl --retry 3 --connect-timeout 15 --max-time 90 -fsSL https://raw.githubusercontent.com/ofwh/locality/9ecd0fa728af1c35f587d409f2f57caa38183301/src/Locality/includes/Fiddler.exe -o .ref/Fiddler.exe.tmp
  mv .ref/Fiddler.exe.tmp .ref/Fiddler.exe
fi
echo 'f5d7ba89a299e7a76da0893d58d24316fdd728b6750e60d04d9649291a8bed76  .ref/Fiddler.exe' | shasum -a 256 -c -
build() {
  mcs -sdk:"$1" -target:library -optimize+ -out:"dist/$2.plugin.dll" -resource:assets/app-store-16.png,app-store-16.png -resource:assets/app-store.png,app-store.png \
    -r:.ref/Fiddler.exe -r:System.Windows.Forms -r:System.Drawing -r:System.Web.Extensions src/*.cs
}
name=$(sed -n 's/.*const string Name = "\([^"]*\)";/\1/p' src/Product.cs)
test -n "$name"
build 4 "$name 4"
build 2 "$name 2"
(cd dist && zip -q -j "$name.new.zip" "$name 4.plugin.dll" "$name 2.plugin.dll" && mv "$name.new.zip" "$name.zip")
