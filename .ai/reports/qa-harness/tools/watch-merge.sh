#!/bin/bash
# Exits (one line on stdout) when the seahare branch is merged into stable, or when stable moves at all.
base=48cf0aed34d0686ced147373ee8bf51f679b7a8d
cd /c/Users/jsvis/orca/workspaces/video-player/bramble || exit 1
while true; do
  git fetch -q origin stable 2>/dev/null || true
  cur=$(git rev-parse origin/stable 2>/dev/null)
  st=$(gh pr list --repo linjingzhu/video-player --head linjingzhu/force-show-near-end --state merged --json number,mergedAt --jq 'if length>0 then "#\(.[0].number) \(.[0].mergedAt)" else empty end' 2>/dev/null || true)
  tip=$(git rev-parse linjingzhu/force-show-near-end 2>/dev/null)
  if [ -n "$st" ]; then echo "SEAHARE_PR_MERGED $st origin/stable=$cur"; exit 0; fi
  if [ -n "$tip" ] && [ "$tip" != "$base" ] && git merge-base --is-ancestor "$tip" "$cur" 2>/dev/null; then echo "SEAHARE_BRANCH_IN_STABLE tip=$tip stable=$cur"; exit 0; fi
  if [ -n "$cur" ] && [ "$cur" != "$base" ]; then echo "STABLE_MOVED $cur $(git log -1 --format=%s "$cur")"; exit 0; fi
  sleep 60
done
