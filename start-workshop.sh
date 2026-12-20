#!/usr/bin/env bash
# (see README for details)
set -e
ROOT="$(cd "$(dirname "$0")" && pwd)"
if [ "$1" = "--demo" ]; then
  export Database__Provider=Sqlite ASPNETCORE_ENVIRONMENT=Development
  echo "Demo mode: local SQLite database"
fi
cd "$ROOT/src/AutoWorkshop.Api"
dotnet run --urls http://localhost:5101 &
API_PID=$!
trap "kill $API_PID 2>/dev/null || true" EXIT
for i in $(seq 1 60); do
  sleep 1
  if curl -s http://localhost:5101/api/health >/dev/null 2>&1; then break; fi
  if ! kill -0 $API_PID 2>/dev/null; then echo "API failed to start - see its error above"; exit 1; fi
done
echo "API OK -> Web: http://localhost:5102  |  Swagger: http://localhost:5101/swagger"
cd "$ROOT/src/AutoWorkshop.Web"
ApiBaseUrl=http://localhost:5101 dotnet run --urls http://localhost:5102
