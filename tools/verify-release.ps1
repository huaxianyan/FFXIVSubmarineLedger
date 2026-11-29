<#
    发布后自检：确认 latest Release 的两个资产都在、校验文件是更新器读得懂的格式。

    为什么要有这一步：v0.1.5 发布时校验文件写成 `SHA-256  <哈希>  <文件名>`，
    更新器取第一个词当哈希，读到 `SHA-256` 就放弃了——所有用户的自动更新全废，
    而且是发出去之后才发现的。跑一遍这个脚本比点开 Release 页看一遍靠谱。
#>
param(
    [string]$Repository = 'huaxianyan/FFXIVSubmarineLedger'
)

$ErrorActionPreference = 'Stop'
$release = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repository/releases/latest" `
    -Headers @{ 'User-Agent' = 'FFXIVSubmarineLedger-verify' }

$tag = $release.tag_name
$version = $tag.TrimStart('v')
Write-Host "latest: $tag"

$names = @($release.assets | ForEach-Object { $_.name })
$zipName = "FFXIVSubmarineLedger-$version.zip"
$shaName = "$zipName.sha256"

$failed = $false
foreach ($expected in @($zipName, $shaName)) {
    if ($names -contains $expected) {
        Write-Host "  ok  $expected"
    }
    else {
        Write-Host "  缺失 $expected（现有资产：$($names -join ', ')）" -ForegroundColor Red
        $failed = $true
    }
}

if (-not $failed) {
    $shaUrl = ($release.assets | Where-Object { $_.name -eq $shaName }).browser_download_url
    # PowerShell 5.1 对非文本响应会塞 byte[]，先统一成字符串。
    $raw = (Invoke-WebRequest -Uri $shaUrl -UseBasicParsing).Content
    $text = if ($raw -is [byte[]]) { [System.Text.Encoding]::UTF8.GetString($raw) } else { [string]$raw }
    $text = $text.Trim()

    # 必须是 `<64 位十六进制>  <文件名>`：更新器按哈希找，不接受算法名前缀。
    if ($text -match '^([0-9a-fA-F]{64})\s+' + [regex]::Escape($zipName) + '$') {
        Write-Host "  ok  校验文件格式（$($Matches[1].Substring(0, 16))…）"
    }
    else {
        Write-Host "  校验文件格式不对：$text" -ForegroundColor Red
        $failed = $true
    }
}

if ($failed) {
    Write-Host '发布自检未通过' -ForegroundColor Red
    exit 1
}

Write-Host '发布自检通过'
