$B = "http://127.0.0.1:7293"

"`n=== Emperizer probe $(Get-Date -f s) ==="
"Port open:";  (Test-NetConnection 127.0.0.1 -Port 7293).TcpTestSucceeded
"Root:";       (Invoke-WebRequest "$B/" -UseBasicParsing).StatusCode
"Panel:";      (Invoke-WebRequest "$B/ControlPanel" -UseBasicParsing).StatusCode
"Rotator:";    (Invoke-WebRequest "$B/Rotator" -UseBasicParsing).StatusCode
"Health:";     (Invoke-WebRequest "$B/api/health" -UseBasicParsing).StatusCode
"Summary:";    (Invoke-WebRequest "$B/api/health/summary" -UseBasicParsing).StatusCode


"Workers:"; (Invoke-WebRequest "$B/api/health/workers" -UseBasicParsing).StatusCode
"Workers JSON:"; (Invoke-WebRequest "$B/api/health/workers" -UseBasicParsing).Content

"Version:"; (Invoke-WebRequest "$B/api/health/version" -UseBasicParsing).Content

