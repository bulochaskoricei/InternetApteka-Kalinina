$ErrorActionPreference='Stop'
$taskRoot=$PSScriptRoot
$server='(localdb)\MSSQLLocalDB'
& sqlcmd -S $server -E -b -Q "IF DB_ID(N'InternetApteka_Kalinina') IS NULL CREATE DATABASE [InternetApteka_Kalinina]"
if($LASTEXITCODE -ne 0){throw 'SQL Server недоступен'}
$env:APTEKA_CONNECTION='Server=(localdb)\MSSQLLocalDB;Database=InternetApteka_Kalinina;Integrated Security=True;TrustServerCertificate=True'
try { & dotnet run --project (Join-Path $taskRoot 'Checks/Apteka.Checks.csproj') -c Release -- --init; if($LASTEXITCODE -ne 0){throw 'Ошибка создания схемы'} } finally {Remove-Item Env:APTEKA_CONNECTION}
