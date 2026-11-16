$cs = "Server=(localdb)\mssqllocaldb;Database=master;Integrated Security=True;"
$conn = New-Object System.Data.SqlClient.SqlConnection($cs)
try {
    $conn.Open()
    Write-Output "Connected to master."

    $sql1 = @"
IF NOT EXISTS (SELECT * FROM sys.server_principals WHERE name = 'IIS APPPOOL\AptitudeApiPool')
BEGIN
    CREATE LOGIN [IIS APPPOOL\AptitudeApiPool] FROM WINDOWS;
END
ALTER SERVER ROLE [sysadmin] ADD MEMBER [IIS APPPOOL\AptitudeApiPool];

IF NOT EXISTS (SELECT * FROM sys.server_principals WHERE name = 'NT AUTHORITY\SYSTEM')
BEGIN
    CREATE LOGIN [NT AUTHORITY\SYSTEM] FROM WINDOWS;
END
ALTER SERVER ROLE [sysadmin] ADD MEMBER [NT AUTHORITY\SYSTEM];

IF NOT EXISTS (SELECT * FROM sys.server_principals WHERE name = 'BUILTIN\Users')
BEGIN
    CREATE LOGIN [BUILTIN\Users] FROM WINDOWS;
END
ALTER SERVER ROLE [sysadmin] ADD MEMBER [BUILTIN\Users];

ALTER DATABASE [AptitudeTestAppDb] SET AUTO_CLOSE OFF;

EXEC sp_configure 'show advanced options', 1;
RECONFIGURE;
EXEC sp_configure 'user instance timeout', 65535;
RECONFIGURE;
"@

    $cmd = New-Object System.Data.SqlClient.SqlCommand($sql1, $conn)
    $cmd.ExecuteNonQuery() | Out-Null
    Write-Output "Logins, sysadmin rights, AUTO_CLOSE OFF, and timeout configured successfully!"

    $conn.Close()
} catch {
    Write-Output ("FAILED: " + $_.Exception.Message)
}
