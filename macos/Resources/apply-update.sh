#!/bin/sh
# The parent prepares new.app in a unique directory on the installation volume.
set -u
pid=$1
installed=$2
work=$3
candidate="$work/new.app"
previous="$work/previous.app"

attempt=0
while kill -0 "$pid" 2>/dev/null; do
    [ "$attempt" -lt 60 ] || exit 1
    sleep 0.15
    attempt=$((attempt + 1))
done

[ -d "$candidate" ] && [ -d "$installed" ] && [ ! -e "$previous" ] || exit 1
if ! mv "$installed" "$previous"; then
    open -n "$installed"
    exit 1
fi
if mv "$candidate" "$installed"; then
    if open -n "$installed"; then
        rm -rf "$previous"
        rmdir "$work"
        exit 0
    fi
    # Keep both bundles if rollback itself fails.
    mv "$installed" "$candidate" || exit 1
fi
if mv "$previous" "$installed"; then
    open -n "$installed"
fi
exit 1
