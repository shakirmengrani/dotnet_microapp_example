#!/usr/bin/env bash

# Exit immediately if a command fails
set -e

# Ensure a project path was passed as the first argument
if [ -z "$1" ]; then
  echo "Error: No project path provided."
  echo "Usage: ./publish-addon.sh <path-to-csproj> [addon-folder-name]"
  echo "Example: ./publish-addon.sh brokerage.user/brokerage.user.csproj user"
  exit 1
fi

PROJECT_PATH="$1"

# Derive addon folder name from argument 2 or automatically from the project filename
if [ -n "$2" ]; then
  ADDON_NAME="$2"
else
  # Extract filename without extension (e.g. brokerage.user.csproj -> brokerage.user)
  PROJECT_NAME=$(basename "$PROJECT_PATH" .csproj)
  # Strip 'brokerage.' prefix if present (e.g. brokerage.user -> user)
  ADDON_NAME="${PROJECT_NAME#brokerage.}"
fi

OUTPUT_DIR="/app/addons/${ADDON_NAME}"

echo "=================================================="
echo "Cleaning project: ${PROJECT_PATH}"
echo "=================================================="
dotnet clean "$PROJECT_PATH" -c Release

echo ""
echo "=================================================="
echo "Publishing ${PROJECT_NAME} -> ${OUTPUT_DIR}"
echo "=================================================="
dotnet publish "$PROJECT_PATH" \
  -c Release \
  -p:IsAddon=true \
  -o "$OUTPUT_DIR"

echo ""
echo "✅ Build and publish complete for '${ADDON_NAME}'!"