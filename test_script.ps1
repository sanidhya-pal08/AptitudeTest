Write-Output "--- TEST 1: Register WITHOUT Token (Should be 401) ---"
$body = @{ email = "hacker@test.com"; password = "Password123!"; role = "Admin" } | ConvertTo-Json
try {
    Invoke-RestMethod -Uri "http://localhost:5108/api/Auth/register" -Method Post -Body $body -ContentType "application/json"
} catch {
    Write-Output $_.Exception.Response.StatusCode
}

Write-Output "
--- TEST 2: Login as Admin to get Token ---"
$adminBody = @{ email = "admin@test.com"; password = "Admin123!" } | ConvertTo-Json
$adminLogin = Invoke-RestMethod -Uri "http://localhost:5108/api/Auth/login" -Method Post -Body $adminBody -ContentType "application/json"
$adminToken = $adminLogin.jwtToken
Write-Output "Admin Token Retrieved Successfully."

Write-Output "
--- TEST 3: Register WITH Admin Token (Should be 200) ---"
$newCandidateBody = @{ email = "new_candidate@test.com"; password = "Password123!"; role = "Candidate" } | ConvertTo-Json
try {
    $response = Invoke-RestMethod -Uri "http://localhost:5108/api/Auth/register" -Method Post -Body $newCandidateBody -ContentType "application/json" -Headers @{Authorization = "Bearer $adminToken"}
    Write-Output $response.message
} catch {
    Write-Output $_.Exception.Response.StatusCode
}

Write-Output "
--- TEST 4: Login as the NEW Candidate to verify DB Creation ---"
$newLoginBody = @{ email = "new_candidate@test.com"; password = "Password123!" } | ConvertTo-Json
try {
    $newLogin = Invoke-RestMethod -Uri "http://localhost:5108/api/Auth/login" -Method Post -Body $newLoginBody -ContentType "application/json"
    Write-Output "New Candidate Login Successful! Token retrieved."
} catch {
    Write-Output $_.Exception.Response.StatusCode
}
