try {
    $ui = Invoke-WebRequest -Uri "http://localhost/" -UseBasicParsing -TimeoutSec 10
    Write-Output "UI Status: $($ui.StatusCode)"
} catch {
    Write-Output "UI Failed: $($_.Exception.Message)"
}

try {
    $api = Invoke-WebRequest -Uri "http://localhost:5000/api/Admin/Candidates" -UseBasicParsing -TimeoutSec 15
    Write-Output "API Status: $($api.StatusCode)"
} catch {
    if ($_.Exception.Response) {
        Write-Output "API Response Code: $($_.Exception.Response.StatusCode.value__)"
    } else {
        Write-Output "API Failed: $($_.Exception.Message)"
    }
}
