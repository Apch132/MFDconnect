#!/bin/sh
set -eu
dest=src/MFDConnect.UI/Assets/Launcher
mkdir -p "$dest"
for n in bezel mount; do
    convert "$1/$n.png" -alpha off -strip -quality 91 "$dest/$n.jpg"
done
for n in osb guard toggle socket unit; do
    convert "$1/$n.png" -resize '570x570>' -strip -colors 240 "PNG8:$dest/$n.png"
done
