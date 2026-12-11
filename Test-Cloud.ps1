$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$root=$PSScriptRoot
$db='ParkingApp_Check_Cloud_'+[Guid]::NewGuid().ToString('N').Substring(0,8)
$base='Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=8;'
function ExecSQL($catalog,$sql){$c=[Data.SqlClient.SqlConnection]::new($base+'Database='+$catalog+';');try{$c.Open();$cmd=$c.CreateCommand();$cmd.CommandText=$sql;$cmd.CommandTimeout=120;[void]$cmd.ExecuteNonQuery()}finally{$c.Dispose()}}
function Check($condition,$label){if(!$condition){throw "FAIL: $label"};Write-Host "PASS: $label"}
$server=$null
try{
  ExecSQL 'master' "CREATE DATABASE [$db]"
  ExecSQL $db ([IO.File]::ReadAllText((Join-Path $root 'Database.sql')))
  ExecSQL $db ([IO.File]::ReadAllText((Join-Path $root 'Migration_Cloud.sql')))
  ExecSQL $db "INSERT Users(Login,PasswordHash,FullName,RoleId) VALUES(N'cloud-admin',N'cloud-admin-password',N'Test Administrator',1)"
  $env:PARKINGAPP_SERVER_CONNECTION=$base+'Database='+$db+';'
  $smoke='cloud-smoke-'+[Guid]::NewGuid().ToString('N');$env:PARKINGAPP_SMOKE_LOGIN=$smoke;$env:PARKINGAPP_SMOKE_UNTIL=[DateTimeOffset]::UtcNow.AddMinutes(20).ToString('O')
  $env:ASPNETCORE_ENVIRONMENT='Development'; $env:ASPNETCORE_URLS='http://127.0.0.1:51879'
  $exe=Join-Path $root 'ParkingApp.Server\bin\Release\net10.0\ParkingApp.Server.dll'
  $server=Start-Process -FilePath 'dotnet' -ArgumentList @('"'+$exe+'"') -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $root 'cloud-test.log') -RedirectStandardError (Join-Path $root 'cloud-test.err')
  $uri='http://127.0.0.1:51879';$ready=$false
  for($i=0;$i -lt 35;$i++){try{$r=Invoke-RestMethod "$uri/health" -TimeoutSec 2;if($r.status -eq 'ready'){$ready=$true;break}}catch{};Start-Sleep -Milliseconds 300}
  Check $ready 'server and isolated database are ready'
  function Call($operation,$body,$token=''){$h=@{};if($token){$h.Authorization='Bearer '+$token};Invoke-RestMethod "$uri/api/v1/$operation" -Method Post -ContentType 'application/json; charset=utf-8' -Headers $h -Body ([Text.Encoding]::UTF8.GetBytes(($body|ConvertTo-Json -Depth 10 -Compress))) -TimeoutSec 15}
  function Deny($operation,$body,$token,$status,$label){try{Call $operation $body $token|Out-Null;throw "FAIL: $label"}catch{if(!$_.Exception.Response -or [int]$_.Exception.Response.StatusCode -ne $status){throw};Write-Host "PASS: $label"}}
  $sp='temporary-password-9341';Check (Call TemporarySmokeCleanup @{login=$smoke;password=$sp}) 'synthetic cleanup preflight'
  $null=Call RegisterGuest @{fullName='Temporary Cloud Smoke Test';login=$smoke;password=$sp;email=''}
  $smokeSession=Call Login @{login=$smoke;password=$sp}
  Deny TemporarySmokeCleanup @{login='cloud-admin';password=$sp} '' 404 'cleanup cannot target a normal user'
  Deny TemporarySmokeCleanup @{login=$smoke;password='bad'} '' 403 'cleanup requires synthetic credentials'
  Check (Call TemporarySmokeCleanup @{login=$smoke;password=$sp}) 'synthetic cleanup succeeds'
  Deny SessionActive @{} $smokeSession.token 401 'cleanup revokes synthetic session'
  # reset rate-limiter clock by separating smoke cleanup from login/registration bucket in server
  $recovery=Call RegisterGuest @{fullName='Cloud Guest';login='cloud-test';password='cloud-test-password';email=''}
  Check ($recovery.Length -gt 20) 'registration returns recovery code'
  $first=Call Login @{login='cloud-test';password='cloud-test-password'}
  $second=Call Login @{login='cloud-test';password='cloud-test-password'}
  Check ($first.id -eq $second.id -and $first.token -ne $second.token -and $first.role -eq 3) 'same account on two independent clients'
  Check ((Call SessionActive @{} $first.token) -and (Call SessionActive @{} $second.token)) 'both sessions are active'
  Deny Spots @{} '' 401 'anonymous cannot view parking'
  Deny AdminSummary @{} $first.token 403 'guest cannot access admin report'
  Deny DirectoryClients @{term='%'} $first.token 403 'guest cannot access private client directory'
  Deny CreateOperator @{fullName='No';login='bad';password='badpassword';email=''} $first.token 403 'guest cannot create operator'
  $spots=Call Spots @{} $first.token
  Check ($spots.columns.Count -eq 5) 'typed spot list round trips'
  $admin=Call Login @{login='cloud-admin';password='cloud-admin-password'}
  Check ($admin.role -eq 1) 'existing account logs in with original password'
  $spot=[int]$spots.rows[0][0]
  Call Request @{spot=$spot;plate='A123BC77';phone='+79990000000';plannedMinutes=120} $first.token|Out-Null
  $pending=Call PendingRequests @{} $admin.token
  Check ($pending.rows.Count -eq 1) 'guest reservation becomes visible to administrator'
  Call ProcessRequest @{id=[int]$pending.rows[0][0];approve=$true} $admin.token|Out-Null
  $after=Call Spots @{} $second.token
  Check ($after.rows[0][3] -ne $spots.rows[0][3]) 'second device sees approved reservation'
  Deny AdminSummary @{} $second.token 403 'role separation survives simultaneous sessions'
  $summary=Call AdminSummary @{} $admin.token
  Check ($summary.rows[0][4] -eq 1) 'administrator statistics reflect shared booking'
  $next=Call ResetPassword @{login='cloud-test';code=$recovery;password='cloud-updated-password'}
  Check ($next -ne $recovery) 'password recovery rotates code'
  Deny SessionActive @{} $first.token 401 'password reset revokes first token'
  Deny SessionActive @{} $second.token 401 'password reset revokes second token'
  $third=Call Login @{login='cloud-test';password='cloud-updated-password'}
  Check ((Call SessionActive @{} $third.token)) 'updated password works'
  Call Logout @{} $third.token|Out-Null
  Deny SessionActive @{} $third.token 401 'logout revokes token'
  $env:PARKINGAPP_API_URL=$uri
  & dotnet (Join-Path $root 'ParkingApp.Checks\bin\Release\net10.0-windows\ParkingApp.Checks.dll') cloud-client
  if($LASTEXITCODE -ne 0){throw 'Desktop client checks failed'}
  Remove-Item Env:PARKINGAPP_API_URL
  Write-Host 'Cloud API checks passed.'
} finally {
  if($server -and !$server.HasExited){Stop-Process -Id $server.Id -Force; $server.WaitForExit(5000)|Out-Null}
  if($db.StartsWith('ParkingApp_Check_Cloud_')){ExecSQL master "ALTER DATABASE [$db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$db];"}
}
