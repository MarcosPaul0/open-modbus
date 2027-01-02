#!/usr/bin/env bash
# Prints version=1.0.0, from the tag that GitHub is running, or from Directory.Build.props where there is no tag.
set -euo pipefail

if [[ ${GITHUB_REF_TYPE:-} == tag ]]; then
  if [[ ! $GITHUB_REF_NAME =~ ^v((0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3}))$ ]]; then
    echo "The tag $GITHUB_REF_NAME is not a v followed by three numbers, such as v1.0.0" >&2
    exit 1
  fi
  echo "version=${BASH_REMATCH[1]}"
else
  version=$(sed -n 's/^ *<Version>\(.*\)<\/Version>$/\1/p' "$(dirname "$0")/../Directory.Build.props")
  echo "version=${version:?}"
fi
