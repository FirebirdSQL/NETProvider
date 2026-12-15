param(
	[Parameter(Mandatory=$True)]$Configuration,
	[Parameter(Mandatory=$True)]$FirebirdSelection,
	[Parameter(Mandatory=$True)]$TestSuite)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue' # Faster downloads with Invoke-RestMethod -- https://stackoverflow.com/a/43477248/33244

$baseDir = Split-Path -Parent $PSCommandPath

. "$baseDir\include.ps1"

$FirebirdConfiguration = @{
	FB50 = @{
		Download = 'https://github.com/FirebirdSQL/NETProvider-tests-infrastructure/raw/master/fb50.7z'
		Executable = '.\firebird.exe'
		Args = @('-a')
	}
	# The embedded suite crashes the Firebird 5.0.0 engine (see HasRows tests), so it runs on the official 5.0.4 release.
	# The official release ships an uninitialized security database and a different firebird.conf, which the
	# other FB50 suites do not work with, so this entry is used only for the embedded suite.
	'FB50-Embedded' = @{
		Download = 'https://github.com/FirebirdSQL/firebird/releases/download/v5.0.4/Firebird-5.0.4.1812-0-windows-x64.zip'
		Executable = '.\firebird.exe'
		Args = @('-a')
		MinimumVersion = [version]'5.0.4'
		ConfigDownload = 'https://github.com/FirebirdSQL/NETProvider-tests-infrastructure/raw/master/fb50.7z'
		ConfigFiles = @('SECURITY5.FDB', 'firebird.conf')
	}
	FB40 = @{
		Download = 'https://github.com/FirebirdSQL/NETProvider-tests-infrastructure/raw/master/fb40.7z'
		Executable = '.\firebird.exe'
		Args = @('-a')
	}
	FB30 = @{
		Download = 'https://github.com/FirebirdSQL/NETProvider-tests-infrastructure/raw/master/fb30.7z'
		Executable = '.\firebird.exe'
		Args = @('-a')
	}
}

$frameworkVersion = 'net10.0'
$testsBaseDir = "$baseDir\src\FirebirdSql.Data.FirebirdClient.Tests"
$testsProviderDir = "$testsBaseDir\bin\$Configuration\$frameworkVersion"

$firebirdProcess = $null

$configurationKey = $FirebirdSelection
if ($FirebirdSelection -eq 'FB50' -and $TestSuite -eq 'Tests-FirebirdClient-Embedded') {
	$configurationKey = 'FB50-Embedded'
}

if ($env:tests_firebird_dir) {
	$firebirdDir = $env:tests_firebird_dir
}
else {
	$firebirdDir = "$env:TEMP\fb_tests\$configurationKey\"
}

function Prepare() {
	echo "=== $($MyInvocation.MyCommand.Name) ==="

	$selectedConfiguration = $FirebirdConfiguration[$configurationKey]
	$fbDownload = $selectedConfiguration.Download
	$fbDownloadName = $fbDownload -Replace '.+/(.+)$','$1'
	if (Test-Path $firebirdDir) {
		rm -Force -Recurse $firebirdDir
	}
	mkdir $firebirdDir | Out-Null

	pushd $firebirdDir
	try {
		echo "Downloading $fbDownload"
		Invoke-RestMethod -Uri $fbDownload -OutFile $fbDownloadName 
		echo "Extracting $fbDownloadName"
		7z x -bsp0 -bso0 $fbDownloadName
		rm $fbDownloadName
		# The embedded client is loaded as fbembed.dll; the official release only ships fbclient.dll.
		if (!(Test-Path .\fbembed.dll)) {
			cp .\fbclient.dll .\fbembed.dll
		}
		if ($selectedConfiguration.ConfigDownload) {
			Invoke-RestMethod -Uri $selectedConfiguration.ConfigDownload -OutFile fb_config.7z
			7z x -y -bsp0 -bso0 fb_config.7z $selectedConfiguration.ConfigFiles
			rm fb_config.7z
		}
		cp -Recurse -Force .\* $testsProviderDir

		ni firebird.log -ItemType File | Out-Null

		echo "Starting Firebird"
		$process = Start-Process -FilePath $selectedConfiguration.Executable -ArgumentList $selectedConfiguration.Args -PassThru
		$fbVersionText = $process.MainModule.FileVersionInfo.FileVersion
		echo "Version: $fbVersionText"
		$script:firebirdProcess = $process
		if ($selectedConfiguration.MinimumVersion) {
			$fbVersion = [version]([regex]::Match($fbVersionText, '\d+\.\d+\.\d+').Value)
			if ($fbVersion -lt $selectedConfiguration.MinimumVersion) {
				throw "Firebird $fbVersion is older than the required $($selectedConfiguration.MinimumVersion)"
			}
		}

		echo "=== END ==="
	}
	finally {
		popd
	}
}

function Cleanup() {
	# Do not write to output (Write-Output, echo) here. Write-Host is ok.
	# -- https://stackoverflow.com/a/45105609

	Write-Host "=== $($MyInvocation.MyCommand.Name) ==="

	$process = $script:firebirdProcess
	if ($process) {
		$process.Kill()
		$process.WaitForExit()
		# give OS time to release all files
		sleep -Milliseconds 100
	}
	rm -Force -Recurse $firebirdDir

	Write-Host "=== END ==="
}

function Tests-All() {
	Tests-FirebirdClient-Default-Compression-CryptRequired
	Tests-FirebirdClient-Default-NoCompression-CryptRequired
	Tests-FirebirdClient-Default-Compression-CryptDisabled
	Tests-FirebirdClient-Default-NoCompression-CryptDisabled
	Tests-FirebirdClient-Embedded
	Tests-EFCore
	Tests-EFCore-Functional
	Tests-EF6
}

function Tests-FirebirdClient-Default-Compression-CryptRequired() {
	Tests-FirebirdClient 'Default' $True 'Required'
}
function Tests-FirebirdClient-Default-NoCompression-CryptRequired() {
	Tests-FirebirdClient 'Default' $False 'Required'
}
function Tests-FirebirdClient-Default-Compression-CryptDisabled() {
	Tests-FirebirdClient 'Default' $True 'Disabled'
}
function Tests-FirebirdClient-Default-NoCompression-CryptDisabled() {
	Tests-FirebirdClient 'Default' $False 'Disabled'
}
function Tests-FirebirdClient-Embedded() {
	Tests-FirebirdClient 'Embedded' $False 'Disabled'
}
function Tests-FirebirdClient($serverType, $compression, $wireCrypt) {
	pushd $testsProviderDir
	try {
		.\FirebirdSql.Data.FirebirdClient.Tests.exe --labels=All "--where=(ServerType==$serverType && Compression==$compression && WireCrypt==$wireCrypt) || Category==NoServer"
		Check-ExitCode
	}
	finally {
		popd
	}
}

function Tests-EF6() {
	pushd "$baseDir\src\EntityFramework.Firebird.Tests\bin\$Configuration\$frameworkVersion"
	try {
		.\EntityFramework.Firebird.Tests.exe --labels=All
		Check-ExitCode
	}
	finally {
		popd
	}
}

function Tests-EFCore() {
	pushd "$baseDir\src\FirebirdSql.EntityFrameworkCore.Firebird.Tests\bin\$Configuration\$frameworkVersion"
	try {
		.\FirebirdSql.EntityFrameworkCore.Firebird.Tests.exe --labels=All
		Check-ExitCode
	}
	finally {
		popd
	}
}
function Tests-EFCore-Functional() {
	pushd "$baseDir\src\FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests"
	try {
		dotnet test --no-build -c $Configuration
		Check-ExitCode
	}
	finally {
		popd
	}
}

try {
	Prepare
	& $TestSuite
}
finally {
	Cleanup
}
