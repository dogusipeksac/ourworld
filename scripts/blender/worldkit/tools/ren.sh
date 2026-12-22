#!/bin/bash
# ren.sh out.jpg az cols names...
S=/private/tmp/claude-501/s/202538450945/scratchpad; o=$1; az=$2; c=$3; shift 3; D=$(mktemp -d $S/rXXXX)
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python $S/render.py -- $D/ $az "$@" 2>&1 | grep -E "^FAIL|Error|line [0-9]+, in"
cd $D && $S/venv/bin/python $S/sheet.py $o $c 400 *.png; rm -rf $D
