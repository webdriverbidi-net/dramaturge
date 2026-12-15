#!/usr/bin/env bash
#
# Publishes the MCP server in a Dramaturge.Tool package to the MCP Registry, once NuGet serves the package. The registry
# reads the package's README to check that it names the server. What is published is the server.json in the package.
#
# It logs in with the GitHub Actions job's OIDC token, so the job needs id-token: write.
#
# Usage: publish-mcp-server.sh <package>

set -euo pipefail

package="${1:?usage: publish-mcp-server.sh <package>}"

# To update, change the version and the checksum, from the release's registry_<version>_checksums.txt, together.
publisher_version=1.8.1
publisher_sha256=a06c9096dcb9727c13555b6be26c7effa707b01f06a4c561ba7a3635443cf2cc

directory=$(mktemp -d)
trap 'rm -rf "$directory"' EXIT
unzip -p "$package" .mcp/server.json > "$directory/server.json"
id=$(jq -r '.packages[0].identifier | ascii_downcase' "$directory/server.json")
version=$(jq -r '.packages[0].version | ascii_downcase' "$directory/server.json")

# NuGet validates a pushed package before serving it, usually within minutes, and serves its README, its file, and its
# metadata at different times. The registry needs the README, and installing the package needs the others.
nuget="https://api.nuget.org"
package_urls=(
  "$nuget/v3-flatcontainer/$id/$version/readme"
  "$nuget/v3-flatcontainer/$id/$version/$id.$version.nupkg"
  "$nuget/v3/registration5-gz-semver2/$id/$version.json"
)

served() {
  local url
  for url in "${package_urls[@]}"; do
    curl --fail --silent --head --output /dev/null "$url" || return 1
  done
}

deadline=$((SECONDS + 1800))
until served; do
  if (( SECONDS >= deadline )); then
    echo "NuGet did not serve $id $version within 30 minutes." >&2
    exit 1
  fi

  echo "Waiting for NuGet to serve $id $version."
  sleep 15
done

curl --fail --silent --show-error --location --retry 5 --output "$directory/publisher.tar.gz" \
  "https://github.com/modelcontextprotocol/registry/releases/download/v$publisher_version/mcp-publisher_linux_amd64.tar.gz"
echo "$publisher_sha256  $directory/publisher.tar.gz" | sha256sum --check
tar xzf "$directory/publisher.tar.gz" -C "$directory" mcp-publisher

cd "$directory"
./mcp-publisher login github-oidc
./mcp-publisher publish
