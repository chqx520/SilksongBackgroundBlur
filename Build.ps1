param(
    [Parameter(Mandatory=$true)][string]$Game,
    [string]$Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $root = Split-Path (Get-Command $Dotnet -CommandType Application | Select-Object -First 1).Source
    $csc = (Get-ChildItem "$root\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName | Select-Object -Last 1).FullName
    if (!$csc) { throw 'A .NET SDK with Roslyn is required.' }
    $managed = Join-Path $Game 'Hollow Knight Silksong_Data\Managed'
    $core = Join-Path $Game 'BepInEx\core'
    $refs = foreach ($lib in @('mscorlib','System','System.Core','netstandard','Assembly-CSharp',
            'Assembly-CSharp-firstpass','TeamCherry.Localization','TeamCherry.SharedUtils','UnityEngine',
            'UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.TextRenderingModule',
            'UnityEngine.AnimationModule','UnityEngine.InputLegacyModule','UnityEngine.ImageConversionModule',
            'UnityEngine.ScreenCaptureModule','UnityEngine.AudioModule','Unity.TextMeshPro','PlayMaker')) {
        "/reference:$managed\$lib.dll"
    }
    $refs += @("/reference:$core\BepInEx.dll","/reference:$core\0Harmony.dll")
    $flags = @('/nologo','/noconfig','/nostdlib+','/langversion:latest','/target:library','/optimize+','/deterministic+','/utf8output','/codepage:65001')
    [void](New-Item -ItemType Directory -Force -Path 'outputs\v2.0.0')
    & $Dotnet $csc @flags @refs /out:outputs\v2.0.0\SilksongBackgroundBlur.dll Plugin.cs BlurRenderer.cs FogRenderer.cs DarknessRenderer.cs Menu.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
} finally { Pop-Location }
