param([switch]$Staged)
$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
try {
    [Console]::InputEncoding = $utf8NoBom
    [Console]::OutputEncoding = $utf8NoBom
} catch { }
$OutputEncoding = $utf8NoBom

function Invoke-GitUtf8 {
    param([string[]]$GitArgs, [string]$WorkDir = $null)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'git'
    $psi.Arguments = ($GitArgs | ForEach-Object {
        if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ }
    }) -join ' '
    if ($WorkDir) { $psi.WorkingDirectory = $WorkDir }
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = $utf8NoBom
    $psi.StandardErrorEncoding = $utf8NoBom
    $p = [System.Diagnostics.Process]::Start($psi)
    $stdout = $p.StandardOutput.ReadToEnd()
    $stderr = $p.StandardError.ReadToEnd()
    $p.WaitForExit()
    return [PSCustomObject]@{ ExitCode = $p.ExitCode; StdOut = $stdout; StdErr = $stderr }
}

function Get-GitLines {
    param([string[]]$GitArgs)
    $r = Invoke-GitUtf8 -GitArgs $GitArgs -WorkDir $repoRoot
    if ($r.ExitCode -ne 0) { throw "git fallo ($($r.ExitCode)): $($r.StdErr.Trim())" }
    if ([string]::IsNullOrEmpty($r.StdOut)) { return @() }
    return @($r.StdOut -split "`r?`n" | Where-Object { $_.Length -gt 0 })
}

function Get-StagedSizes {
    param([string[]]$RelPaths)
    $map = @{}
    if ($RelPaths.Count -eq 0) { return $map }
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'git'
    $psi.Arguments = 'cat-file --batch-check="%(objectsize)"'
    $psi.WorkingDirectory = $repoRoot
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = $utf8NoBom
    $psi.StandardErrorEncoding = $utf8NoBom
    $p = [System.Diagnostics.Process]::Start($psi)
    $outTask = $p.StandardOutput.ReadToEndAsync()
    $errTask = $p.StandardError.ReadToEndAsync()
    $sw = New-Object System.IO.StreamWriter($p.StandardInput.BaseStream, $utf8NoBom)
    foreach ($rel in $RelPaths) { $sw.Write(":$rel`n") }
    $sw.Flush(); $sw.Close()
    $out = $outTask.GetAwaiter().GetResult()
    $null = $errTask.GetAwaiter().GetResult()
    $p.WaitForExit()
    $lines = @($out -split "`r?`n")
    for ($i = 0; $i -lt $RelPaths.Count -and $i -lt $lines.Count; $i++) {
        $val = $lines[$i].Trim()
        if ($val -match '^\d+$') { $map[$RelPaths[$i]] = [long]$val }
    }
    return $map
}

function Get-StagedTexts {
    param([string[]]$RelPaths)
    $map = @{}
    if ($RelPaths.Count -eq 0) { return $map }
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'git'
    $psi.Arguments = 'cat-file --batch'
    $psi.WorkingDirectory = $repoRoot
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $p = [System.Diagnostics.Process]::Start($psi)
    $ms = New-Object System.IO.MemoryStream
    $copyTask = $p.StandardOutput.BaseStream.CopyToAsync($ms)
    $errTask = $p.StandardError.ReadToEndAsync()
    $sw = New-Object System.IO.StreamWriter($p.StandardInput.BaseStream, $utf8NoBom)
    foreach ($rel in $RelPaths) { $sw.Write(":$rel`n") }
    $sw.Flush(); $sw.Close()
    $null = $copyTask.GetAwaiter().GetResult()
    $null = $errTask.GetAwaiter().GetResult()
    $p.WaitForExit()
    $buf = $ms.ToArray()
    $pos = 0
    foreach ($rel in $RelPaths) {
        if ($pos -ge $buf.Length) { break }
        $nl = [Array]::IndexOf($buf, [byte]10, $pos)
        if ($nl -lt 0) { break }
        $hdr = $utf8NoBom.GetString($buf, $pos, $nl - $pos).TrimEnd("`r")
        $pos = $nl + 1
        if ($hdr.EndsWith(' missing')) { continue }
        $parts = $hdr.Split(' ')
        if ($parts.Length -lt 3) { break }
        $len = [int]$parts[2]
        if ($pos + $len -gt $buf.Length) { break }
        $map[$rel] = $utf8NoBom.GetString($buf, $pos, $len)
        $pos += $len + 1
    }
    return ,$map
}

$rootRes = Invoke-GitUtf8 -GitArgs @('rev-parse', '--show-toplevel')
if ($rootRes.ExitCode -ne 0) { throw 'Ejecuta esta comprobacion dentro del repositorio.' }
$repoRoot = $rootRes.StdOut.Trim()
Push-Location -LiteralPath $repoRoot
try {
    $problems = [System.Collections.Generic.List[string]]::new()
    $warnings = [System.Collections.Generic.List[string]]::new()
    if ($Staged) {
        $checkFiles = @(Get-GitLines @('-c', 'core.quotepath=false', 'diff', '--cached', '--name-only', '--diff-filter=ACMR'))
        $assetFiles = @(Get-GitLines @('-c', 'core.quotepath=false', 'ls-files', '--cached', '--', 'Assets'))
        $stagedSizes = Get-StagedSizes $checkFiles
        $textNeeded = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($rel in $checkFiles) {
            if ($rel -match '\.(cs|unity|prefab|asset|meta|mat|controller|anim|json|yaml|yml|shader|hlsl|cginc|uss|uxml)$') { [void]$textNeeded.Add($rel) }
        }
        foreach ($rel in $assetFiles) {
            if ($rel.EndsWith('.meta')) { [void]$textNeeded.Add($rel) }
        }
        foreach ($rel in @('ProjectSettings/ProjectVersion.txt','Packages/manifest.json','Packages/packages-lock.json','ProjectSettings/EditorSettings.asset','ProjectSettings/VersionControlSettings.asset')) {
            [void]$textNeeded.Add($rel)
        }
        $stagedTexts = Get-StagedTexts @($textNeeded)
    } else {
        $assetFiles = @(Get-ChildItem -LiteralPath Assets -Recurse -File | ForEach-Object { $_.FullName.Substring($repoRoot.Length + 1).Replace('\','/') })
        $checkFiles = @(Get-GitLines @('-c', 'core.quotepath=false', 'ls-files', '--cached', '--others', '--exclude-standard'))
        $stagedSizes = $null
        $stagedTexts = $null
    }
    function Read-RepoText([string]$rel) {
        if ($Staged) {
            if ($stagedTexts.ContainsKey($rel)) { return $stagedTexts[$rel] }
            $r = Invoke-GitUtf8 -GitArgs @('show', ":$rel") -WorkDir $repoRoot
            if ($r.ExitCode -ne 0) { return $null }
            return $r.StdOut
        }
        if (Test-Path -LiteralPath $rel -PathType Leaf) { return [IO.File]::ReadAllText((Join-Path $repoRoot $rel)) }
        return $null
    }
    foreach ($rel in $checkFiles) {
        if ($rel -match '^(Library|Temp|Obj|Logs|UserSettings|Build|Builds|\.vs|\.idea)/') { $problems.Add("Archivo generado incluido: $rel") }
        if ($Staged) {
            if (!$stagedSizes.ContainsKey($rel)) { $problems.Add("No se pudo leer tamano en indice: $rel"); continue }
            $bytes = $stagedSizes[$rel]
        } elseif (Test-Path -LiteralPath $rel -PathType Leaf) { $bytes = (Get-Item -LiteralPath $rel).Length } else { continue }
        if ($bytes -ge 100MB) { $problems.Add("Archivo >=100 MiB: $rel. Evaluar Git LFS antes de incluirlo.") }
        elseif ($bytes -ge 50MB) { $warnings.Add("Archivo >=50 MiB: $rel. Evaluar Git LFS.") }
        if ($rel -match '\.(cs|unity|prefab|asset|meta|mat|controller|anim|json|yaml|yml|shader|hlsl|cginc|uss|uxml)$') {
            $content = Read-RepoText $rel
            if ($content -match '(?m)^(<<<<<<< .+|=======|>>>>>>> .+)\r?$') { $problems.Add("Marcadores de conflicto: $rel") }
        }
    }
    $paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($rel in $assetFiles) { [void]$paths.Add($rel) }
    $guids = @{}
    foreach ($rel in $assetFiles) {
        if ($rel.EndsWith('.meta')) {
            $asset = $rel.Substring(0,$rel.Length-5)
            $isFolder = $false
            if ($Staged) { $isFolder = @($assetFiles | Where-Object { $_.StartsWith($asset + '/', [StringComparison]::Ordinal) }).Count -gt 0 }
            else { $isFolder = Test-Path -LiteralPath $asset -PathType Container }
            $metaText = Read-RepoText $rel
            if ($metaText -match '(?m)^folderAsset:\s*yes\s*$') { $isFolder = $true }
            if (!$paths.Contains($asset) -and !$isFolder) { $problems.Add("Meta sin su asset: $rel") }
            $text = Read-RepoText $rel
            if ($text -match '(?m)^guid:\s*([a-fA-F0-9]{32})\s*$') {
                $guid = $Matches[1].ToLowerInvariant()
                if ($guids.ContainsKey($guid)) { $problems.Add("GUID duplicado: $rel y $($guids[$guid])") } else { $guids[$guid]=$rel }
            } else { $problems.Add("Meta sin GUID valido: $rel") }
        } elseif (!$paths.Contains($rel + '.meta')) { $problems.Add("Falta incluir el .meta de: $rel") }
    }
    # Also detect case-only collisions that break on another operating system.
    $folded=@{}
    foreach ($rel in $assetFiles) {
        $key=$rel.ToLowerInvariant()
        if ($folded.ContainsKey($key) -and $folded[$key] -cne $rel) { $problems.Add("Colision de mayusculas: $rel / $($folded[$key])") }
        $folded[$key]=$rel
    }
    foreach ($rel in @('ProjectSettings/ProjectVersion.txt','Packages/manifest.json','Packages/packages-lock.json')) {
        if ($null -eq (Read-RepoText $rel)) { $problems.Add("Falta archivo de reproducibilidad: $rel") }
    }
    $editor = Read-RepoText 'ProjectSettings/EditorSettings.asset'
    if ($editor -notmatch '(?m)^\s*m_SerializationMode:\s*2\s*$') { $problems.Add('Activar Asset Serialization = Force Text.') }
    $vcs = Read-RepoText 'ProjectSettings/VersionControlSettings.asset'
    if ($vcs -notmatch 'm_Mode:\s*Visible Meta Files') { $problems.Add('Activar Version Control = Visible Meta Files.') }
    foreach ($rel in @('Packages/manifest.json','Packages/packages-lock.json')) {
        $json=Read-RepoText $rel
        if ($null -ne $json) { try { $null=ConvertFrom-Json -InputObject $json } catch { $problems.Add("JSON no valido: $rel") } }
    }
    foreach ($w in $warnings) { Write-Host "AVISO: $w" -ForegroundColor Yellow }
    foreach ($p in $problems) { Write-Host "ERROR: $p" -ForegroundColor Red }
    if ($problems.Count) { Write-Host "Comprobacion fallida: $($problems.Count) problema(s). No se modificaron archivos."; exit 1 }
    Write-Host "OK: metadatos, GUID, conflictos, archivos grandes y configuracion revisados. Modo staged: $Staged" -ForegroundColor Green
} finally { Pop-Location }
