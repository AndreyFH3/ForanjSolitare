#!/bin/sh
# From the repository root, compare the index or a pull request diff.
set -eu
if [ "$#" -eq 0 ]; then
    set -- --cached
elif [ "$#" -eq 1 ]; then
    set -- "$1...HEAD"
else
    echo "Usage: sh Tools/check-docs.sh [base-commit]" >&2
    exit 2
fi
paths=$(git -c core.quotePath=false diff --no-renames --name-only "$@" --)
docs=$(git diff --no-renames --name-only --diff-filter=AM "$@" -- ProjectDocs)
failed=0
while IFS= read -r path; do
    case "$path" in
        Assets/_Project/Scripts/*/*)
            module=${path#Assets/_Project/Scripts/}
            module=${module%%/*}
            case "$module" in
                Domain|Generation|Application|Presentation|Bootstrap|Editor) ;;
                *) module=Unknown ;;
            esac ;;
        Assets/_Project/Editor/*) module=Editor ;;
        Assets/_Project/Tests/*) module=Tests ;;
        Assets/Scenes/*.unity) module=Presentation ;;
        Assets/_Project/Configs/GameConfig.asset) module=Bootstrap ;;
        Assets/_Project/Configs/Generation/*) module=Generation ;;
        Assets/_Project/*)
            case "$path" in
                *.cs|*.asmdef) module=Unknown ;;
                *.tss|*.uxml|*.uss|*.png|*.prefab|*.unity|*.asset|*.anim|*.controller) module=Presentation ;;
                *) continue ;;
            esac ;;
        Assets/Plugins/*|Assets/Demigiant/*) continue ;;
        Assets/*.cs|Assets/*.asmdef) module=Unknown ;;
        *) continue ;;
    esac
    if [ "$module" = Unknown ]; then
        echo "Unmapped system: $path. Update Tools/check-docs.sh or move the file." >&2
        failed=1
        continue
    fi
    doc="ProjectDocs/$module.md"
    if ! printf '%s\n' "$docs" | grep -Fxq "$doc"; then
        echo "$path requires a staged update to $doc" >&2
        failed=1
    fi
done <<EOF
$paths
EOF
exit "$failed"
