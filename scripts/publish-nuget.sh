#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd -- "$script_dir/.." && pwd)"
project_dir="$repo_root/src/MiniBP"
package_dir="$(mktemp -d)"
nuget_config="$(mktemp)"
chmod 600 "$nuget_config"

cleanup() {
    rm -rf -- "$package_dir"
    rm -f -- "$nuget_config"
}
trap cleanup EXIT

if ! command -v dotnet >/dev/null 2>&1; then
    printf 'Error: dotnet SDK is required.\n' >&2
    exit 1
fi

read -r -p "Nexus NuGet feed URL: " nexus_url
read -r -p "Nexus username: " nexus_username
read -r -s -p "Nexus password: " nexus_password
printf '\n'

if [[ ! "$nexus_url" =~ ^https?://[^[:space:]]+$ ]]; then
    printf 'Error: enter a valid HTTP(S) NuGet repository URL.\n' >&2
    exit 1
fi
if [[ -z "$nexus_username" || -z "$nexus_password" ]]; then
    printf 'Error: Nexus username and password are required.\n' >&2
    exit 1
fi

export NEXUS_URL="$nexus_url"
export NEXUS_USERNAME="$nexus_username"
export NEXUS_PASSWORD="$nexus_password"

python3 - "$nuget_config" <<'PY'
import os
import sys
import xml.etree.ElementTree as ET

root = ET.Element("configuration")
sources = ET.SubElement(root, "packageSources")
ET.SubElement(sources, "clear")
ET.SubElement(sources, "add", key="nexus", value=os.environ["NEXUS_URL"])
credentials = ET.SubElement(root, "packageSourceCredentials")
nexus = ET.SubElement(credentials, "nexus")
ET.SubElement(nexus, "add", key="Username", value=os.environ["NEXUS_USERNAME"])
ET.SubElement(nexus, "add", key="ClearTextPassword", value=os.environ["NEXUS_PASSWORD"])
ET.SubElement(nexus, "add", key="ValidAuthenticationTypes", value="basic")
ET.ElementTree(root).write(sys.argv[1], encoding="utf-8", xml_declaration=True)
PY

unset NEXUS_PASSWORD
unset nexus_password

projects=(
    "$project_dir/MiniBP.BPMS/MiniBP.BPMS.csproj"
    "$project_dir/MiniBP.Persistence.EntityFrameworkCore/MiniBP.Persistence.EntityFrameworkCore.csproj"
)

for project in "${projects[@]}"; do
    dotnet pack "$project" --configuration Release --output "$package_dir"
done

shopt -s nullglob
packages=("$package_dir"/*.nupkg)
if (( ${#packages[@]} != ${#projects[@]} )); then
    printf 'Error: expected %d NuGet packages, found %d.\n' "${#projects[@]}" "${#packages[@]}" >&2
    exit 1
fi

for package in "${packages[@]}"; do
    printf 'Publishing %s\n' "$(basename -- "$package")"
    dotnet nuget push "$package" \
        --source nexus \
        --api-key "$nexus_username" \
        --configfile "$nuget_config" \
        --skip-duplicate
done

printf 'Published %d package(s) to %s\n' "${#packages[@]}" "$nexus_url"
