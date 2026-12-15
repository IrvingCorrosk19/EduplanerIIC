# Crea en una copia local los indices y claves que el modelo vigente aun exige.
# No sustituye area_name_key ni activity_types_name_key: esas unicidades
# ya estan materializadas por colegio en area_name_school_key y
# activity_types_name_school_key. Diagnose no deja cambios confirmados.
param(
    [Parameter(Mandatory = $true)][string]$Database,
    [ValidateSet('Diagnose', 'Apply')][string]$Mode = 'Diagnose',
    [switch]$QaDocker
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$appSettings = Join-Path $root 'appsettings.Development.json'
$cfg = Get-Content $appSettings -Raw | ConvertFrom-Json
$cs = $cfg.ConnectionStrings.DefaultConnection
if ($cs -notmatch 'Host=localhost') { throw 'La reparacion solo acepta Host=localhost.' }
if ($QaDocker -and $Database -ne 'kronoschool_qa') { throw 'QaDocker solo opera sobre kronoschool_qa.' }
$env:PGPASSWORD = ([regex]::Match($cs, 'Password=([^;]+)')).Groups[1].Value
$user = ([regex]::Match($cs, 'Username=([^;]+)')).Groups[1].Value
$psql = 'C:\Program Files\PostgreSQL\18\bin\psql.exe'

function Invoke-Psql([string]$sql) {
    $tmp = Join-Path $env:TEMP ("ks-repair-" + [guid]::NewGuid().ToString('N') + '.sql')
    $payload = $sql
    if ($QaDocker) {
        $payload = "DO `$guard`$ BEGIN IF current_database() <> 'kronoschool_qa' THEN RAISE EXCEPTION 'base inesperada'; END IF; END `$guard`$;`n" + $sql
    }
    [System.IO.File]::WriteAllText($tmp, $payload)
    try {
        if ($QaDocker) {
            $remote = '/tmp/' + [IO.Path]::GetFileName($tmp)
            & scp -q $tmp "homestead-vps:${remote}"
            if ($LASTEXITCODE -ne 0) { throw 'scp hacia QA fallo' }
            $remoteCmd = "sed -i 's/\r$//' $remote && docker cp $remote kronoschool-qa-db:$remote && docker exec kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -v ON_ERROR_STOP=1 -t -A -F '|' -f $remote; rc=`$?; docker exec kronoschool-qa-db rm -f $remote >/dev/null 2>&1; rm -f $remote; exit `$rc"
            $out = & ssh homestead-vps $remoteCmd
            if ($LASTEXITCODE -ne 0) { throw "psql fallo contra kronoschool_qa" }
            return @($out | Where-Object { $_ -ne $null -and $_.Trim() -ne '' -and $_.Trim() -ne 'DO' })
        }
        $out = & $psql -h localhost -p 5432 -U $user -d $Database -v ON_ERROR_STOP=1 -t -A -F '|' -f $tmp
        if ($LASTEXITCODE -ne 0) { throw "psql fallo contra $Database" }
        return @($out | Where-Object { $_ -ne $null -and $_.Trim() -ne '' })
    } finally {
        Remove-Item $tmp -Force -ErrorAction SilentlyContinue
    }
}

function Get-Calls([string]$up, [string]$name) {
    $needle = "migrationBuilder.$name("
    $found = @()
    $i = 0
    while (($p = $up.IndexOf($needle, $i)) -ge 0) {
        $start = $p + $needle.Length
        $depth = 1
        $j = $start
        while ($j -lt $up.Length -and $depth -gt 0) {
            $ch = $up[$j]
            if ($ch -eq '(') { $depth++ }
            elseif ($ch -eq ')') { $depth-- }
            $j++
        }
        $found += $up.Substring($start, $j - $start - 1)
        $i = $j
    }
    return $found
}

function Get-Arg([string]$body, [string]$arg) {
    $m = [regex]::Match($body, "$arg\s*:\s*`"([^`"]+)`"")
    if ($m.Success) { return $m.Groups[1].Value }
    return $null
}

$equivalents = @{
    'area_name_key' = 'area_name_school_key'
    'activity_types_name_key' = 'activity_types_name_school_key'
}
$existingIndexes = [System.Collections.Generic.HashSet[string]]::new([string[]](Invoke-Psql "SELECT indexname FROM pg_indexes WHERE schemaname = 'public';"), [StringComparer]::Ordinal)
$existingConstraints = [System.Collections.Generic.HashSet[string]]::new([string[]](Invoke-Psql "SELECT conname FROM pg_constraint WHERE connamespace = 'public'::regnamespace;"), [StringComparer]::Ordinal)

$statements = New-Object System.Collections.Generic.List[string]
$script:stopped = $false
foreach ($file in @(Get-ChildItem (Join-Path $root 'Migrations') -Filter '*.cs' | Where-Object { $_.Name -notlike '*.Designer.cs' -and $_.Name -ne 'SchoolDbContextModelSnapshot.cs' })) {
    if ($script:stopped) { break }
    $text = Get-Content $file.FullName -Raw
    $start = $text.IndexOf('void Up(')
    if ($start -lt 0) { continue }
    $down = $text.IndexOf('void Down(', $start)
    if ($down -lt 0) { $down = $text.Length }
    $up = $text.Substring($start, $down - $start)
    $up = [regex]::Replace($up, '(?s)/\*.*?\*/', '')
    $up = (($up -split "`n" | Where-Object { $_.Trim() -notmatch '^\s*//' }) -join "`n")

    foreach ($call in @(Get-Calls $up 'CreateIndex')) {
        $index = Get-Arg $call 'name'
        $table = Get-Arg $call 'table'
        if (-not $index -or -not $table) { continue }
        if ($existingIndexes.Contains($index)) { continue }
        if ($equivalents.ContainsKey($index)) {
            $alt = $equivalents[$index]
            $def = @(Invoke-Psql "SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND indexname = '$alt';") -join ' '
            if (($def -match 'UNIQUE') -and ($def -match 'name') -and ($def -match 'school_id')) {
                Write-Output "EQUIVALENCIA $index cubierta por $alt"
                continue
            }
            Write-Output "DETENIDO indice $index sin la equivalencia por colegio"
            $script:stopped = $true
            break
        }
        $cols = @()
        $array = [regex]::Match($call, 'columns\s*:\s*new\[\]\s*\{([^}]+)\}')
        if ($array.Success) {
            $cols = @([regex]::Matches($array.Groups[1].Value, '"([^"]+)"') | ForEach-Object { $_.Groups[1].Value })
        } else {
            $one = Get-Arg $call 'column'
            if ($one) { $cols = @($one) }
        }
        if ($cols.Count -eq 0) {
            Write-Output "DETENIDO indice $index sin columnas legibles"
            $script:stopped = $true
            break
        }
        $unique = $call -match 'unique\s*:\s*true'
        $quoted = ($cols | ForEach-Object { '"' + ($_ -replace '"','') + '"' }) -join ', '
        $kind = $(if ($unique) { 'UNIQUE INDEX' } else { 'INDEX' })
        if ($unique) {
            $dupSql = "SELECT count(*) FROM (SELECT 1 FROM `"$table`" GROUP BY $quoted HAVING count(*) > 1) d;"
            $dups = [int]((Invoke-Psql $dupSql) -join '')
            if ($dups -gt 0) {
                Write-Output "DETENIDO indice unico $index : $dups grupos duplicados en $table ($quoted). No se cambia el dato."
                $script:stopped = $true
                break
            }
        }
        $statements.Add("CREATE $kind IF NOT EXISTS `"$index`" ON `"$table`" ($quoted);") | Out-Null
        Write-Output "CREAR indice $index en $table ($quoted)"
    }

    foreach ($call in @(Get-Calls $up 'AddForeignKey')) {
        $constraint = Get-Arg $call 'name'
        $table = Get-Arg $call 'table'
        $column = Get-Arg $call 'column'
        $principal = Get-Arg $call 'principalTable'
        $principalColumn = Get-Arg $call 'principalColumn'
        if (-not $constraint -or $existingConstraints.Contains($constraint)) { continue }
        $orphans = [int]((Invoke-Psql @"
SELECT count(*) FROM "$table" t
WHERE t."$column" IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM "$principal" p WHERE p."$principalColumn" = t."$column");
"@) -join '')
        if ($orphans -gt 0) {
            Write-Output "DETENIDO clave $constraint : $orphans referencias huerfanas en $table.$column hacia $principal. No se elige ni se borra el dato."
            $script:stopped = $true
            break
        }
        $statements.Add(@"
DO `$do`$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = '$constraint') THEN
        ALTER TABLE "$table"
            ADD CONSTRAINT "$constraint"
            FOREIGN KEY ("$column") REFERENCES "$principal" ("$principalColumn");
    END IF;
END
`$do`$;
"@) | Out-Null
        Write-Output "CREAR clave $constraint $table.$column -> $principal.$principalColumn huerfanos=0"
    }
}

$proof = @'
DO $proof$
DECLARE
    school_a uuid;
    school_b uuid;
    shared_name text := 'KS-REPAIR-AREA-NOMBRE';
BEGIN
    SELECT id INTO school_a FROM schools ORDER BY id LIMIT 1;
    SELECT id INTO school_b FROM schools WHERE id <> school_a ORDER BY id LIMIT 1;
    IF school_a IS NULL OR school_b IS NULL THEN
        RAISE EXCEPTION 'Se necesitan dos colegios para probar area_name_school_key';
    END IF;
    INSERT INTO area (id, name, school_id, is_global, display_order, is_active, created_at)
    VALUES (gen_random_uuid(), shared_name, school_a, false, 0, true, now());
    INSERT INTO area (id, name, school_id, is_global, display_order, is_active, created_at)
    VALUES (gen_random_uuid(), shared_name, school_b, false, 0, true, now());
    BEGIN
        INSERT INTO area (id, name, school_id, is_global, display_order, is_active, created_at)
        VALUES (gen_random_uuid(), shared_name, school_a, false, 0, true, now());
        RAISE EXCEPTION 'area_name_school_key permitio duplicar el nombre dentro del mismo colegio';
    EXCEPTION
        WHEN unique_violation THEN
            NULL;
    END;
    RAISE EXCEPTION 'PRUEBA_REVERTIDA dos colegios comparten el nombre y el mismo colegio no puede duplicarlo';
END
$proof$;
'@

$widthDefault = @(Invoke-Psql "SELECT column_default FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'school_id_card_settings' AND column_name = 'page_width_mm';") -join ''
$heightDefault = @(Invoke-Psql "SELECT column_default FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'school_id_card_settings' AND column_name = 'page_height_mm';") -join ''
if ($widthDefault -notmatch '55') {
    $statements.Add('ALTER TABLE school_id_card_settings ALTER COLUMN page_width_mm SET DEFAULT 55;') | Out-Null
    Write-Output 'AJUSTAR default page_width_mm a 55. El valor ya guardado no se reescribe.'
}
if ($heightDefault -notmatch '85') {
    $statements.Add('ALTER TABLE school_id_card_settings ALTER COLUMN page_height_mm SET DEFAULT 85;') | Out-Null
    Write-Output 'AJUSTAR default page_height_mm a 85. El valor ya guardado no se reescribe.'
}
$unique = New-Object System.Collections.Generic.List[string]
$seen = @{}
foreach ($statement in $statements) {
    if ($seen.ContainsKey($statement)) { continue }
    $seen[$statement] = $true
    $unique.Add($statement) | Out-Null
}
$statements = $unique
Write-Output "base=$Database modo=$Mode acciones=$($statements.Count)"
if (-not $script:stopped) {
    $probeFile = Join-Path $env:TEMP 'ks-area-proof.sql'
    $guard = ''
    if ($QaDocker) {
        $guard = "DO `$guard`$ BEGIN IF current_database() <> 'kronoschool_qa' THEN RAISE EXCEPTION 'base inesperada'; END IF; END `$guard`$;`n"
    }
    [System.IO.File]::WriteAllText($probeFile, $guard + "BEGIN;`n$proof`nROLLBACK;")
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    if ($QaDocker) {
        $remote = '/tmp/' + [IO.Path]::GetFileName($probeFile)
        & scp -q $probeFile "homestead-vps:${remote}"
        $remoteCmd = "sed -i 's/\r$//' $remote && docker cp $remote kronoschool-qa-db:$remote && docker exec kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -v ON_ERROR_STOP=1 -f $remote; rc=`$?; docker exec kronoschool-qa-db rm -f $remote >/dev/null 2>&1; rm -f $remote; exit `$rc"
        $probe = & ssh homestead-vps $remoteCmd 2>&1 | Out-String
    } else {
        $probe = & $psql -h localhost -p 5432 -U $user -d $Database -f $probeFile 2>&1 | Out-String
    }
    $ErrorActionPreference = $previous
    Remove-Item $probeFile -Force -ErrorAction SilentlyContinue
    if ($probe -notmatch 'PRUEBA_REVERTIDA') { throw $probe }
    Write-Output 'PRUEBA area_name_school_key revertida: dos colegios comparten el nombre y el mismo colegio queda rechazado'
}
if ($Mode -eq 'Diagnose') {
    Write-Output 'DIAGNOSE sin escritura confirmada'
} elseif ($script:stopped) {
    Write-Output 'APPLY detenido. No se escribieron objetos.'
} else {
    if ($statements.Count -gt 0) {
        Invoke-Psql ("BEGIN;`n" + ($statements -join "`n") + "`nCOMMIT;") | Out-Null
    }
    Write-Output "APPLY objetos_escritos=$($statements.Count)"
}

if ($script:stopped) { exit 3 }
exit 0
