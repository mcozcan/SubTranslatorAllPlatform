#! /bin/bash
# Used by build-appimage.sh (python-appimage recipe). {{ python-executable }} is filled in by python-appimage.
export PYTHONPATH="${APPDIR}/opt/subtitle-translator${PYTHONPATH:+:$PYTHONPATH}"
exec {{ python-executable }} -s -m subtitle_translator "$@"
