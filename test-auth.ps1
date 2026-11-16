try {
    $res = Invoke-WebRequest -Uri "http://localhost:5000/api/Auth/login" -Method Post -ContentType "application/json" -Body '{"email":"admin@test.com","password":"Password123!","tenantId":"default"}' -UseBasicParsing -TimeoutSec 10
    Write-Output "API Auth Login Response: $($res.StatusCode)"
    Write-Output $res.Content
} catch {
    if ($_.Exception.Response) {
        Write-Output "API Auth Login Response: $($_.Exception.Response.StatusCode.value__)"
        $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
        Write-Output $reader.ReadToEnd()
    } else {
        Write-Output "Error: $($_.Exception.Message)"
    }
}
