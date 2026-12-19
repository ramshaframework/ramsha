#!/usr/bin/env bash
set -uo pipefail

SCOPE="${1:-all}"
CONFIGURATION="${2:-Release}"
FILTER="${3:-}"
TESTS_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

PROJECTS=()
case "$SCOPE" in
  all)
    while IFS= read -r proj; do PROJECTS+=("$proj"); done < <(find "$TESTS_ROOT/framework" "$TESTS_ROOT/modules" "$TESTS_ROOT/integration" -name '*.csproj' | sort)
    ;;
  framework|modules|integration)
    while IFS= read -r proj; do PROJECTS+=("$proj"); done < <(find "$TESTS_ROOT/$SCOPE" -name '*.csproj' | sort)
    ;;
  legacy)
    PROJECTS=("$TESTS_ROOT/Ramsha.Tests/Ramsha.Tests.csproj")
    ;;
  *)
    if [[ -f "$SCOPE" ]]; then
      PROJECTS=("$SCOPE")
    else
      while IFS= read -r proj; do PROJECTS+=("$proj"); done < <(find "$TESTS_ROOT/framework" "$TESTS_ROOT/modules" "$TESTS_ROOT/integration" -name "*${SCOPE}*.csproj" | sort)
    fi
    ;;
esac

if [[ ${#PROJECTS[@]} -eq 0 ]]; then
  echo "No test projects matched scope '$SCOPE'." >&2
  exit 1
fi

PASSED=()
FAILED=()

for proj in "${PROJECTS[@]}"; do
  name="$(basename "$proj" .csproj)"
  echo ""
  echo "=== Testing $name ($CONFIGURATION) ==="

  args=(test "$proj" --configuration "$CONFIGURATION")
  if [[ -n "$FILTER" ]]; then
    args+=(--filter "$FILTER")
  fi

  if dotnet "${args[@]}"; then
    PASSED+=("$name")
  else
    FAILED+=("$name")
  fi
done

echo ""
echo "========================================"
echo "Summary: ${#PASSED[@]} passed, ${#FAILED[@]} failed (total ${#PROJECTS[@]})"
if [[ ${#FAILED[@]} -gt 0 ]]; then
  echo "Failed projects: ${FAILED[*]}" >&2
  exit 1
fi
echo "All selected test projects passed."
