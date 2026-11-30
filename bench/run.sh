#!/usr/bin/env bash
set -euo pipefail

architecture="${1:?usage: bench/run.sh monolith|services [rate ...]}"
shift
rates=("$@")
[[ ${#rates[@]} -gt 0 ]] || rates=(25 50 100)

case "$architecture" in
  monolith) entry=monolith; port=5100; enrollment_db=twincourse ;;
  services) entry=gateway; port=5200; enrollment_db=enrollment ;;
  *) echo "unknown architecture: $architecture" >&2; exit 1 ;;
esac

cd "$(dirname "$0")"
export COMPOSE_FILE="${COMPOSE_FILE:-compose.$architecture.yaml}"
compose=(docker compose)
results="results/$architecture"
mkdir -p "$results"
chmod a+rwx "$results"

k6() {
  docker run --rm --network twincourse-bench --cpus 1 -v "$PWD:/bench" \
    -e BASE_URL="http://$entry:8080" "$@" grafana/k6:2.4.0 run --quiet "/bench/${K6_SCRIPT}"
}

ready() {
  local zero=00000000-0000-0000-0000-000000000000
  for path in /api/courses "/api/students/$zero/wallet" "/api/enrollments/$zero" "/api/students/$zero/notifications"; do
    local code
    code=$(curl -s -o /dev/null -w '%{http_code}' "http://localhost:$port$path" || true)
    [[ "$code" =~ ^[234] ]] || return 1
  done
}

sql() {
  "${compose[@]}" exec -T postgres psql -U postgres -d "$1" -Atc "$2"
}

row_writes() {
  sleep 2
  sql postgres "SELECT sum(tup_inserted + tup_updated + tup_deleted) FROM pg_stat_database"
}

enrollments() {
  sql "$enrollment_db" "SELECT count(*) FROM enrollment.enrollments"
}

"${compose[@]}" build --quiet
"${compose[@]}" down -v --remove-orphans >/dev/null 2>&1 || true

started=$(date +%s.%N)
"${compose[@]}" up -d --quiet-pull
until ready; do sleep 0.2; done
startup=$(printf '%.1f' "$(echo "$(date +%s.%N) - $started" | bc)")

sleep 10
{
  echo "$architecture: $("${compose[@]}" ps -q | wc -l) containers, ready $startup s after 'up'"
  docker stats --no-stream --format '  {{.Name}} {{.MemUsage}}' $("${compose[@]}" ps -q)
} | tee "$results/idle.txt"

K6_SCRIPT=enrollment.js k6 -e RATE=10 -e SECONDS=30 -e RESULT="$architecture/warmup" > /dev/null
K6_SCRIPT=seat-race.js k6 -e RACES=30 -e RESULT="$architecture/seat-race" | tee "$results/seat-race.txt"

sleep 30
writes_before=$(row_writes); enrollments_before=$(enrollments)
K6_SCRIPT=enrollment.js k6 -e RATE=40 -e SECONDS=40 -e RESULT="$architecture/cost" > /dev/null &
sleep 35
cpu=0
for _ in 1 2 3 4 5; do
  sample=$(docker stats --no-stream --format '{{.CPUPerc}}' $("${compose[@]}" ps -q) | tr -d '%' | paste -sd+ | bc)
  cpu=$(echo "$cpu + $sample" | bc)
  sleep 2
done
wait
writes=$(( $(row_writes) - writes_before )); count=$(( $(enrollments) - enrollments_before ))
{
  echo "$architecture at 40 enrollments/s"
  echo "  CPU in use               $(printf '%.2f' "$(echo "$cpu / 5 / 100" | bc -l)") cores"
  echo "  rows written per enroll  $(printf '%.1f' "$(echo "$writes / $count" | bc -l)") (includes the top-up)"
} | tee "$results/cost.txt"
for rate in "${rates[@]}"; do
  sleep 30
  K6_SCRIPT=enrollment.js k6 -e RATE="$rate" -e SECONDS=60 -e RESULT="$architecture/enrollment-$rate" | tee "$results/enrollment-$rate.txt"
done

"${compose[@]}" down -v >/dev/null 2>&1
