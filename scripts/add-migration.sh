#!/usr/bin/env bash
set -euo pipefail

# Generates a Mini-BP EF Core migration and removes the SQLite design-time store types
# (.HasColumnType("TEXT"), .HasColumnType("INTEGER"), ...) so the migration stays provider-agnostic and the
# schema-qualified operations it contains apply to SQL Server, PostgreSQL, and SQLite alike.
#
# Usage: scripts/add-migration.sh <MigrationName>

name="${1:-}"
if [[ -z "$name" ]]; then
    echo "Usage: $0 <MigrationName>" >&2
    exit 1
fi

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
src_dir="$script_dir/../src/MiniBP"
migrations_dir="$src_dir/MiniBP.Persistence.EntityFrameworkCore/Migrations"

cd "$src_dir"
dotnet ef migrations add "$name" \
    --project MiniBP.Persistence.EntityFrameworkCore \
    --startup-project MiniBP.Persistence.EntityFrameworkCore \
    --output-dir Migrations

for file in "$migrations_dir"/*_"$name"*.cs "$migrations_dir/MiniBpDbContextModelSnapshot.cs"; do
    [ -f "$file" ] || continue
    # Snapshot/designer files put .HasColumnType(...) on its own line, so the statement's semicolon has
    # to be re-attached to the previous line after the call is removed.
    perl -0pi -e 's/\.HasColumnType\("(?:TEXT|INTEGER|REAL|BLOB)"\)//g; s/\n[ \t]*;\n/;\n/g' "$file"
    perl -pi -e 's/\btype: "(?:TEXT|INTEGER|REAL|BLOB)", ?//g' "$file"
done

echo "Migration '$name' generated with provider-agnostic column types."
