#!/bin/sh
set -eu
helper="$(cd "$(dirname "$0")/../Resources" && pwd)/apply-update.sh"
root=$(mktemp -d)
cd "$root"
mkdir bin
cat > bin/open <<'EOF'
#!/bin/sh
version=$(cat "$2/version") || exit 1
echo "$version" >> launches
[ "$scenario:$version" != "launch-fails:new" ]
EOF
cat > bin/mv <<'EOF'
#!/bin/sh
if [ "$scenario" = move-fails ] && [ "$1" = "$work/new.app" ]; then exit 1; fi
command -p mv "$@"
EOF
chmod +x bin/open bin/mv
PATH="$root/bin:$PATH"
export PATH scenario work

for scenario in success move-fails launch-fails; do
    mkdir "$scenario"
    cd "$root/$scenario"
    work="$PWD/replacement"
    installed="$PWD/Cat Keyboard's.app"
    mkdir -p "$work/new.app" "$installed"
    echo old > "$installed/version"
    echo new > "$work/new.app/version"
    if sh "$helper" 2147483647 "$installed" "$work"; then
        [ "$scenario" = success ]
        [ "$(cat "$installed/version")" = new ]
        [ ! -e "$work" ]
    else
        [ "$scenario" != success ]
        [ "$(cat "$installed/version")" = old ]
        [ "$(cat "$work/new.app/version")" = new ]
    fi
    [ "$(tail -n 1 launches)" = "$(cat "$installed/version")" ]
    cd "$root"
done
cd /
case "$root" in /*) rm -rf "$root";; esac
echo 'Update install, move failure, and launch rollback passed.'
