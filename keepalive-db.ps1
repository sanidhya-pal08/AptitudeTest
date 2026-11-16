# keepalive-db.ps1
$cs = "Server=(localdb)\mssqllocaldb;Database=master;Integrated Security=True;"
& sqllocaldb start .\AptitudeDB
$conn = New-Object System.Data.SqlClient.SqlConnection($cs)
$conn.Open()
Write-Output "KEEPALIVE_CONNECTED"

# Keep the connection open indefinitely
while ($true) {
    Start-Sleep -Seconds 60
}
