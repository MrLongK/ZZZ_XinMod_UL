$q = Get-CimInstance Win32_Process -Filter "Name='powershell.exe'"
foreach ($p in $q) { "{0} :: {1}" -f $p.ProcessId, $p.CommandLine }
