$cs = "Server=np:\\.\pipe\LOCALDB#SH026175\tsql\query;Database=AptitudeTestAppDb;Integrated Security=True;"
$conn = New-Object System.Data.SqlClient.SqlConnection($cs)
try {
    $conn.Open()
    Write-Output "CONNECTED SUCCESSFULLY VIA DIRECT PIPE"
    $conn.Close()
} catch {
    Write-Output ("FAILED: " + $_.Exception.Message)
}
