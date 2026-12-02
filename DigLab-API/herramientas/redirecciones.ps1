<#
.SYNOPSIS
    Escribe en Web.config las redirecciones de ensamblados con las versiones que hay en bin\.

.DESCRIPTION
    Cada paquete trae versiones distintas de sus dependencias (System.Memory, Newtonsoft.Json...).
    En una aplicación web, quien decide cuál se carga es Web.config: sin estas redirecciones, IIS
    falla al cargar MySql.Data o Web API. Este guion las calcula de lo que realmente va en bin\ y las
    escribe entre <!--REDIRECCIONES--> y <!--/REDIRECCIONES-->. Lo llaman probar_local.ps1 y
    crear_paquete.ps1; no hace falta correrlo a mano.

.EXAMPLE
    .\redirecciones.ps1 -Sitio ..\src\DigLab.Api
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Sitio,
    # Otro Web.config donde escribirlas (el del paquete); vacío: el del sitio.
    [string]$WebConfig
)

$ErrorActionPreference = 'Stop'
$Sitio = (Resolve-Path $Sitio).Path
if (-not $WebConfig) { $WebConfig = Join-Path $Sitio 'Web.config' }
$bin = Join-Path $Sitio 'bin'
if (-not (Test-Path (Join-Path $bin 'DigLab.Api.dll'))) { throw "No hay $bin\DigLab.Api.dll: compila primero." }

$texto = New-Object Text.StringBuilder
foreach ($archivo in Get-ChildItem $bin -Filter *.dll | Sort-Object Name) {
    $nombre = [Reflection.AssemblyName]::GetAssemblyName($archivo.FullName)
    $token = -join ($nombre.GetPublicKeyToken() | ForEach-Object { $_.ToString('x2') })
    if (-not $token) { continue }
    [void]$texto.AppendLine('      <dependentAssembly>')
    [void]$texto.AppendLine("        <assemblyIdentity name=""$($nombre.Name)"" publicKeyToken=""$token"" culture=""neutral"" />")
    [void]$texto.AppendLine("        <bindingRedirect oldVersion=""0.0.0.0-$($nombre.Version)"" newVersion=""$($nombre.Version)"" />")
    [void]$texto.AppendLine('      </dependentAssembly>')
}

$contenido = [IO.File]::ReadAllText($WebConfig)
$patron = '(?s)(<!--REDIRECCIONES-->).*?(\s*<!--/REDIRECCIONES-->)'
if ($contenido -notmatch $patron) { throw "$WebConfig no tiene las marcas <!--REDIRECCIONES--> y <!--/REDIRECCIONES-->." }
$nuevo = [regex]::Replace($contenido, $patron, { param($m) $m.Groups[1].Value + "`r`n" + $texto.ToString().TrimEnd() + $m.Groups[2].Value })
[xml]$nuevo | Out-Null
if ($nuevo -ne $contenido) {
    [IO.File]::WriteAllText($WebConfig, $nuevo, (New-Object Text.UTF8Encoding $true))
    Write-Host "   Redirecciones actualizadas en $WebConfig" -ForegroundColor DarkGray
}
