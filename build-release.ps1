# Run in PowerShell from a clean source checkout. Never include local session data.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ("meter-build-" + [guid]::NewGuid())
$stage = Join-Path $work 'Codex-Token'
$outDir = Join-Path $root 'dist'
$files = @(
 'TokenMeter.cs','Update.cs','UpdateTests.cs','MeterTests.cs',
 'demo.mjs','session.mjs','test.mjs','session.test.mjs',
 'README.md','README.en.md','CHANGELOG.md','build-release.ps1','docs/session.png','docs/context.png',
 '一键安装.cmd','编译圆钮.cmd','安装插件.cmd','查看用量.cmd','新电脑安装说明.txt',
 'marketplace/.agents/plugins/marketplace.json',
 'marketplace/plugins/token-usage/.codex-plugin/plugin.json',
 'marketplace/plugins/token-usage/skills/token-usage/SKILL.md',
 'marketplace/plugins/token-usage/skills/token-usage/usage.mjs'
)
foreach($rel in $files){
 $dst = Join-Path $stage $rel
 [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst)) | Out-Null
 Copy-Item -LiteralPath (Join-Path $root $rel) -Destination $dst
}
Push-Location -LiteralPath $stage
try {
 cmd.exe /d /c "编译圆钮.cmd"
 if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
 $version = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $stage 'SessionButton.exe')).Version.ToString(3)
 $plugin = Get-Content -LiteralPath 'marketplace/plugins/token-usage/.codex-plugin/plugin.json' -Raw -Encoding UTF8 | ConvertFrom-Json
 if ($plugin.version -ne $version) {throw 'Plugin and app versions must match'}
 foreach ($test in 'test.mjs','session.test.mjs'){
  node $test
  if ($LASTEXITCODE -ne 0) {throw $test}
 }
} finally {Pop-Location}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Directory]::CreateDirectory($outDir) | Out-Null
$name='Codex-Token-Windows.zip'
$zip=Join-Path $work $name
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$true,[Text.Encoding]::UTF8)
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path "$fx\csc.exe")) {$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319'}
$tester=Join-Path $work 'UpdateTests.exe'
& "$fx\csc.exe" /nologo /define:UPDATE_TESTS /target:exe /main:UpdateTests /codepage:65001 /reference:"$fx\WPF\UIAutomationClient.dll" /reference:"$fx\WPF\UIAutomationTypes.dll" /reference:"$fx\WPF\WindowsBase.dll" /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /out:"$tester" "$stage\TokenMeter.cs" "$stage\Update.cs" "$stage\UpdateTests.cs"
if ($LASTEXITCODE -ne 0) {throw 'Updater tests could not compile'}
& $tester $zip $version --mapped
if ($LASTEXITCODE -ne 0) {throw 'Updater tests failed'}
$digest='sha256:'+(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$manifest=@{tag_name="v$version";assets=@(@{name=$name;digest=$digest})} | ConvertTo-Json -Depth 4 -Compress
Copy-Item -LiteralPath $zip -Destination (Join-Path $outDir $name) -Force
[IO.File]::WriteAllText((Join-Path $outDir 'update.json'),$manifest,[Text.UTF8Encoding]::new($false))
Write-Host "Release v$version prepared in $outDir"
Write-Host $digest
