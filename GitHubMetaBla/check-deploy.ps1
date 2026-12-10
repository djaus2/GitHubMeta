# Check deployment of GitHubMetaBla on Azure - Use -TailLog option for live logs

param(
	[string]$AppName = "GitHubMetaBla",

	[string]$ResourceGroup = "DJsGamePlan2",

	[string]$SubscriptionId,

	[switch]$TailLogs,

	[switch]$ShowSettingValues
)

$ErrorActionPreference = "Stop"

function Assert-AzCli {
	if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
		throw "Azure CLI (az) is not installed or not on PATH."
	}
}

function Set-Subscription {
	param([string]$SubId)
	if ($SubId) {
		Write-Host "Setting subscription: $SubId" -ForegroundColor Cyan
		az account set --subscription $SubId | Out-Null
	}
}

Assert-AzCli

Write-Host "Checking Azure login..." -ForegroundColor Cyan
az account show 1>$null 2>$null
if ($LASTEXITCODE -ne 0) {
	throw "Not logged in. Run: az login"
}

Set-Subscription -SubId $SubscriptionId

Write-Host "`n=== Web App State ===" -ForegroundColor Green
$state = az webapp show `
	--name $AppName `
	--resource-group $ResourceGroup `
	--query "{name:name,state:state,defaultHostName:defaultHostName,location:location}" `
	--output json | ConvertFrom-Json
$state | Format-List

Write-Host "`n=== App Settings ===" -ForegroundColor Green
if ($ShowSettingValues) {
	# Warning: may print sensitive values
	az webapp config appsettings list `
		--name $AppName `
		--resource-group $ResourceGroup `
		--output table
}
else {
	# Safer: show only setting names
	az webapp config appsettings list `
		--name $AppName `
		--resource-group $ResourceGroup `
		--query "[].name" `
		--output table
	Write-Host "(Values hidden. Use -ShowSettingValues to include values.)" -ForegroundColor Yellow
}

if ($TailLogs) {
	Write-Host "`n=== Live Logs (Ctrl+C to stop) ===" -ForegroundColor Green
	az webapp log tail --name $AppName --resource-group $ResourceGroup
}
else {
	Write-Host "`nLog tail skipped. Use -TailLogs to stream logs." -ForegroundColor Yellow
}
