#!/usr/bin/env bash
set -eu

if ! command -v dotnet >/dev/null; then
  export PATH="$HOME/.dotnet:$PATH"
fi

dotnet test LastOrders.slnx
