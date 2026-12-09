# Starts the local PostgreSQL the API uses in Development (port 54329), if it isn't already running.
# Run by Libreglot.Api's build in Debug, so F5 in Visual Studio or `dotnet run` brings the database up.
# Looks for a portable PostgreSQL in $env:LIBREGLOT_PGSQL, else %LOCALAPPDATA%\pgsql-17 (with bin\ in pgsql\ and data\).
# Does nothing when it isn't installed there (for example, a database in Docker or Supabase).
param([int] $Port = 54329)

$root = if ($env:LIBREGLOT_PGSQL) { $env:LIBREGLOT_PGSQL } else { Join-Path $env:LOCALAPPDATA 'pgsql-17' }
$pgCtl = Join-Path $root 'pgsql\bin\pg_ctl.exe'
$data = Join-Path $root 'data'
if (-not (Test-Path $pgCtl) -or -not (Test-Path $data)) { exit 0 }

$listening = Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue
if ($listening) { exit 0 }

# Detached: pg_ctl stays attached to its console otherwise, and the build would wait for it.
$log = Join-Path $root 'postgres.log'
Start-Process -WindowStyle Hidden -FilePath $pgCtl -ArgumentList 'start', '-D', "`"$data`"", '-l', "`"$log`"", '-o', "`"-p $Port`""

for ($i = 0; $i -lt 20; $i++) {
    Start-Sleep -Milliseconds 500
    if (Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue) {
        Write-Host "PostgreSQL started on port $Port."
        exit 0
    }
}
Write-Warning "PostgreSQL didn't start on port $Port; see $log."
exit 0
