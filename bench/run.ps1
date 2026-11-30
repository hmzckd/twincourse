param(
    [Parameter(Mandatory)]
    [ValidateSet('monolith', 'services')]
    [string] $Architecture,

    [int[]] $Rates = @(25, 50, 100)
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$entry = if ($Architecture -eq 'monolith') { 'monolith' } else { 'gateway' }
$port = if ($Architecture -eq 'monolith') { 5100 } else { 5200 }
$enrollmentDb = if ($Architecture -eq 'monolith') { 'twincourse' } else { 'enrollment' }
$composeFile = "compose.$Architecture.yaml"
$results = "results/$Architecture"
New-Item -ItemType Directory -Force $results | Out-Null

function Get-K6Arguments([string] $Script, [string[]] $Variables) {
    $arguments = @('run', '--rm', '--network', 'twincourse-bench', '--cpus', '1', '-v', "${PWD}:/bench",
        '-e', "BASE_URL=http://${entry}:8080")
    foreach ($variable in $Variables) { $arguments += @('-e', $variable) }
    return $arguments + @('grafana/k6:2.4.0', 'run', '--quiet', "/bench/$Script")
}

function Invoke-K6([string] $Script, [string[]] $Variables) {
    $arguments = Get-K6Arguments $Script $Variables
    & docker @arguments
}

function Invoke-Sql([string] $Database, [string] $Query) {
    docker compose -f $composeFile exec -T postgres psql -U postgres -d $Database -Atc $Query
}

function Get-RowWrites {
    Start-Sleep -Seconds 2
    [long](Invoke-Sql 'postgres' 'SELECT sum(tup_inserted + tup_updated + tup_deleted) FROM pg_stat_database')
}

function Get-Enrollments {
    [long](Invoke-Sql $enrollmentDb 'SELECT count(*) FROM enrollment.enrollments')
}

function Test-Ready {
    $zero = [guid]::Empty
    foreach ($path in '/api/courses', "/api/students/$zero/wallet", "/api/enrollments/$zero", "/api/students/$zero/notifications") {
        try {
            $code = [int](Invoke-WebRequest "http://localhost:$port$path" -UseBasicParsing).StatusCode
        }
        catch {
            $code = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
        }
        if ($code -lt 200 -or $code -ge 500) { return $false }
    }
    return $true
}

docker compose -f $composeFile build --quiet
docker compose -f $composeFile down -v --remove-orphans | Out-Null

$watch = [Diagnostics.Stopwatch]::StartNew()
docker compose -f $composeFile up -d --quiet-pull
while (-not (Test-Ready)) { Start-Sleep -Milliseconds 200 }
$startup = [math]::Round($watch.Elapsed.TotalSeconds, 1)

Start-Sleep -Seconds 10
$containers = docker compose -f $composeFile ps -q
& {
    "${Architecture}: $(@($containers).Count) containers, ready $startup s after 'up'"
    docker stats --no-stream --format '  {{.Name}} {{.MemUsage}}' @containers
} | Tee-Object -FilePath "$results/idle.txt"

Invoke-K6 'enrollment.js' @('RATE=10', 'SECONDS=30', "RESULT=$Architecture/warmup") | Out-Null
Invoke-K6 'seat-race.js' @('RACES=30', "RESULT=$Architecture/seat-race") | Tee-Object -FilePath "$results/seat-race.txt"

Start-Sleep -Seconds 30
$writesBefore = Get-RowWrites
$enrollmentsBefore = Get-Enrollments
$load = Start-Job -ScriptBlock { param($arguments) & docker @arguments } `
    -ArgumentList (, (Get-K6Arguments 'enrollment.js' @('RATE=40', 'SECONDS=40', "RESULT=$Architecture/cost")))
Start-Sleep -Seconds 35
$cpu = 0.0
foreach ($sample in 1..5) {
    foreach ($percent in docker stats --no-stream --format '{{.CPUPerc}}' @containers) {
        $cpu += [double]::Parse($percent.TrimEnd('%'), [Globalization.CultureInfo]::InvariantCulture)
    }
    Start-Sleep -Seconds 2
}
$load | Wait-Job | Remove-Job
$writes = (Get-RowWrites) - $writesBefore
$count = (Get-Enrollments) - $enrollmentsBefore
& {
    "$Architecture at 40 enrollments/s"
    "  CPU in use               $(($cpu / 5 / 100).ToString('0.00', [Globalization.CultureInfo]::InvariantCulture)) cores"
    "  rows written per enroll  $(($writes / $count).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture)) (includes the top-up)"
} | Tee-Object -FilePath "$results/cost.txt"
foreach ($rate in $Rates) {
    Start-Sleep -Seconds 30
    Invoke-K6 'enrollment.js' @("RATE=$rate", 'SECONDS=60', "RESULT=$Architecture/enrollment-$rate") |
        Tee-Object -FilePath "$results/enrollment-$rate.txt"
}

docker compose -f $composeFile down -v | Out-Null
