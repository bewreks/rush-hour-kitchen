$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
foreach($variant in @(@('baseline',18766),@('linear',18767))) {
 $name=$variant[0];$port=$variant[1]
 $directory=Join-Path $root "work/manual-$name-web"
 if(!(Test-Path -LiteralPath (Join-Path $directory 'index.html'))){throw "Build is missing: $directory. Run build.ps1 first."}
 if(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue){Write-Output "Already listening: http://127.0.0.1:$port/";continue}
 $process=Start-Process python -WindowStyle Hidden -ArgumentList @('-m','http.server',"$port",'--bind','127.0.0.1','--directory',$directory) -RedirectStandardOutput "$root/work/server-$name.log" -RedirectStandardError "$root/work/server-$name-error.log" -PassThru
 Write-Output "http://127.0.0.1:$port/ (PID $($process.Id))"
}
