#!/usr/bin/env bash
set -e

export PATH="$PATH:/root/.dotnet/tools"

# ==============================================================================
# Usage: ./migrate.sh [MODULE_NAME] [MIGRATION_NAME]
# Example: ./migrate.sh brokerage.user addRoleUserRole
# ==============================================================================

MODULE_INPUT="${1:-brokerage.user}"
MIGRATION_NAME="${2:-addRoleUserRole}"
STARTUP_INPUT="brokerage.core"

MODULE_DIR="./${MODULE_INPUT}"
STARTUP_DIR="./${STARTUP_INPUT}"

MODULE_PROJECT="$(find "$MODULE_DIR" -maxdepth 1 -name "*.csproj" 2>/dev/null | head -n 1)"
STARTUP_PROJECT="$(find "$STARTUP_DIR" -maxdepth 1 -name "*.csproj" 2>/dev/null | head -n 1)"

echo "=========================================="
echo "      EF Core Migration Deployment        "
echo "=========================================="
echo " Module Project  : ${MODULE_PROJECT}"
echo " Startup Project : ${STARTUP_PROJECT}"
echo " Migration Name  : ${MIGRATION_NAME}"
echo "=========================================="

# 1. Build Addon Module
echo ""
echo "🛠️  [Step 1/4] Building Addon Module (${MODULE_INPUT})..."
dotnet build "$MODULE_PROJECT" -c Debug -p:IsAddon=true

# 2. Sync compiled DLLs into Core target bin & /app/addons
echo ""
echo "📂 [Step 2/4] Syncing compiled plugin into Core runtime path..."
CORE_BIN="${STARTUP_DIR}/bin/Debug/net10.0"
ADDON_BIN="${MODULE_DIR}/bin/Debug/net10.0"
ADDON_PLUGINS_DIR="/app/addons"

mkdir -p "$CORE_BIN"
mkdir -p "$ADDON_PLUGINS_DIR"

if [ -d "$ADDON_BIN" ]; then
    cp -u "$ADDON_BIN"/*.dll "$CORE_BIN"/ 2>/dev/null || true
    cp -u "$ADDON_BIN"/*.dll "$ADDON_PLUGINS_DIR"/ 2>/dev/null || true
fi

# 3. Build Core Host
echo ""
echo "🛠️  [Step 3/4] Building Core Host (${STARTUP_INPUT})..."
dotnet build "$STARTUP_PROJECT" -c Debug

# 4. Run EF Core Migration targeting CORE (Where 'Database' context lives)
echo ""
echo "📦 [Step 4/4] Generating Migration '${MIGRATION_NAME}' inside Core host..."
dotnet ef migrations add "$MIGRATION_NAME" \
    --project "$MODULE_PROJECT" \
    --startup-project "$STARTUP_PROJECT" \
    --output-dir "Migrations"

echo ""
echo "🚀 Applying Migration to PostgreSQL Database..."
dotnet ef database update \
    --project "$STARTUP_PROJECT" \
    --startup-project "$STARTUP_PROJECT"

echo ""
echo "=========================================="
echo "✅ Migration completed successfully!"
echo "=========================================="