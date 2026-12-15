# Reconcilia __EFMigrationsHistory con el esquema ya materializado.
# Diagnose no escribe. Apply inserta solo migraciones cuyas comprobaciones pasan.
# Si AddEnrollmentYearGuard figura aplicada y falta el indice de matricula activa,
# Apply retira esa fila. Con duplicados sin resolver no declara la base reconciliada.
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
if ($cs -notmatch 'Host=localhost') { throw 'La reconciliacion solo acepta Host=localhost.' }
if ($QaDocker -and $Database -ne 'kronoschool_qa') { throw 'QaDocker solo opera sobre kronoschool_qa.' }
$env:PGPASSWORD = ([regex]::Match($cs, 'Password=([^;]+)')).Groups[1].Value
$user = ([regex]::Match($cs, 'Username=([^;]+)')).Groups[1].Value
$psql = 'C:\Program Files\PostgreSQL\18\bin\psql.exe'

function Invoke-Psql([string]$sql) {
    $tmp = Join-Path $env:TEMP ("ks-reconcile-" + [guid]::NewGuid().ToString('N') + '.sql')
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

function Get-UpBody([string]$text) {
    $start = $text.IndexOf('void Up(')
    if ($start -lt 0) { return '' }
    $down = $text.IndexOf('void Down(', $start)
    if ($down -lt 0) { $down = $text.Length }
    $body = $text.Substring($start, $down - $start)
    $body = [regex]::Replace($body, '(?s)/\*.*?\*/', '')
    $lines = $body -split "`n" | Where-Object { $_.Trim() -notmatch '^\s*//' }
    return ($lines -join "`n")
}

function Add-Req($list, $migrationId, $kind, $name, $detail) {
    $list.Add([pscustomobject]@{
        MigrationId = $migrationId
        Kind = $kind
        Name = $name
        Detail = $detail
    }) | Out-Null
}

$designers = Get-ChildItem (Join-Path $root 'Migrations') -Filter '*.Designer.cs'
$migrations = foreach ($file in $designers) {
    $text = Get-Content $file.FullName -Raw
    $m = [regex]::Match($text, '\[Migration\("([^"]+)"\)\]')
    if ($m.Success) { $m.Groups[1].Value }
}
$migrations = @($migrations | Sort-Object)
if ($migrations.Count -eq 0) { throw 'No se encontraron migraciones en el ensamblado.' }

$reqs = New-Object System.Collections.Generic.List[object]
$drops = New-Object System.Collections.Generic.List[object]
foreach ($id in $migrations) {
    $path = Join-Path $root ("Migrations\" + $id + ".cs")
    if (-not (Test-Path $path)) { throw "Falta el archivo de la migracion $id" }
    $up = Get-UpBody (Get-Content $path -Raw)
    foreach ($m in [regex]::Matches($up, 'CreateTable\(\s*name:\s*"([^"]+)"')) {
        Add-Req $reqs $id 'table' $m.Groups[1].Value ''
    }
    foreach ($m in [regex]::Matches($up, 'AddColumn<[^>]+>\(\s*name:\s*"([^"]+)"\s*,\s*table:\s*"([^"]+)"')) {
        Add-Req $reqs $id 'column' ($m.Groups[2].Value + '.' + $m.Groups[1].Value) ''
    }
    foreach ($m in [regex]::Matches($up, 'CreateIndex\(\s*name:\s*"([^"]+)"')) {
        Add-Req $reqs $id 'index' $m.Groups[1].Value ''
    }
    foreach ($m in [regex]::Matches($up, 'AddForeignKey\(\s*name:\s*"([^"]+)"')) {
        Add-Req $reqs $id 'constraint' $m.Groups[1].Value ''
    }
    foreach ($m in [regex]::Matches($up, 'DropTable\(\s*name:\s*"([^"]+)"')) {
        $drops.Add([pscustomobject]@{ MigrationId = $id; Kind = 'table'; Name = $m.Groups[1].Value }) | Out-Null
    }
    foreach ($m in [regex]::Matches($up, 'DropColumn\(\s*name:\s*"([^"]+)"\s*,\s*table:\s*"([^"]+)"')) {
        $drops.Add([pscustomobject]@{ MigrationId = $id; Kind = 'column'; Name = ($m.Groups[2].Value + '.' + $m.Groups[1].Value) }) | Out-Null
    }
    foreach ($m in [regex]::Matches($up, 'DropIndex\(\s*name:\s*"([^"]+)"')) {
        $drops.Add([pscustomobject]@{ MigrationId = $id; Kind = 'index'; Name = $m.Groups[1].Value }) | Out-Null
    }
    foreach ($m in [regex]::Matches($up, 'DROP TABLE IF EXISTS\s+([a-zA-Z0-9_]+)')) {
        $drops.Add([pscustomobject]@{ MigrationId = $id; Kind = 'table'; Name = $m.Groups[1].Value }) | Out-Null
    }
    foreach ($m in [regex]::Matches($up, 'DROP INDEX IF EXISTS\s+"?([a-zA-Z0-9_]+)"?')) {
        $drops.Add([pscustomobject]@{ MigrationId = $id; Kind = 'index'; Name = $m.Groups[1].Value }) | Out-Null
    }
    foreach ($m in [regex]::Matches($up, 'CREATE TABLE IF NOT EXISTS\s+([a-zA-Z0-9_]+)')) {
        Add-Req $reqs $id 'table' $m.Groups[1].Value ''
    }
    foreach ($m in [regex]::Matches($up, 'CREATE(?:\s+UNIQUE)?\s+INDEX IF NOT EXISTS\s+"?([a-zA-Z0-9_]+)"?')) {
        Add-Req $reqs $id 'index' $m.Groups[1].Value ''
    }
    foreach ($m in [regex]::Matches($up, 'ADD COLUMN IF NOT EXISTS\s+([a-zA-Z0-9_]+)')) {
        $table = [regex]::Match($up.Substring(0, $m.Index), 'ALTER TABLE\s+([a-zA-Z0-9_]+)\s*$', 'Multiline,RightToLeft')
        if (-not $table.Success) {
            $table = [regex]::Match($up.Substring(0, $m.Index), 'ALTER TABLE\s+([a-zA-Z0-9_]+)', 'RightToLeft')
        }
        if ($table.Success) { Add-Req $reqs $id 'column' ($table.Groups[1].Value + '.' + $m.Groups[1].Value) '' }
    }
    foreach ($m in [regex]::Matches($up, "ADD CONSTRAINT\s+([a-zA-Z0-9_]+)")) {
        Add-Req $reqs $id 'constraint' $m.Groups[1].Value ''
    }
}

# Cambios de datos que siguen siendo observables despues de aplicar la cadena.
Add-Req $reqs '20260331234930_IdCardPageDefaults55x85Mm' 'default' 'school_id_card_settings.page_width_mm' '55'
Add-Req $reqs '20260331234930_IdCardPageDefaults55x85Mm' 'default' 'school_id_card_settings.page_height_mm' '85'
Add-Req $reqs '20260318022201_EmailApiConfigurationReplaceResend' 'data' 'email_api_configurations.active_or_empty' 'la tabla existe; el alta inicial solo corre si no hay una configuracion activa'
Add-Req $reqs '20260912160021_AddAttendanceSubjectId' 'table' 'attendance_subject_backfill_20260912' 'respaldo del backfill'
Add-Req $reqs '20260912160021_AddAttendanceSubjectId' 'table' 'attendance_unambiguous_teacher_subject_20260912' 'mapa usado por el backfill'
Add-Req $reqs '20260912160021_AddAttendanceSubjectId' 'table' 'attendance_unresolved_subject_inventory_20260912' 'inventario de filas sin materia inequívoca'
Add-Req $reqs '20260912160021_AddAttendanceSubjectId' 'table' 'attendance_duplicate_identity_inventory_20260912' 'inventario de duplicados conservados'

$catalog = @{
    Tables = [System.Collections.Generic.HashSet[string]]::new([string[]](Invoke-Psql "SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'public' AND c.relkind = 'r';"), [StringComparer]::Ordinal)
    Columns = [System.Collections.Generic.HashSet[string]]::new([string[]](Invoke-Psql "SELECT table_name || '.' || column_name FROM information_schema.columns WHERE table_schema = 'public';"), [StringComparer]::Ordinal)
    Indexes = [System.Collections.Generic.HashSet[string]]::new([string[]](Invoke-Psql "SELECT indexname FROM pg_indexes WHERE schemaname = 'public';"), [StringComparer]::Ordinal)
    Constraints = [System.Collections.Generic.HashSet[string]]::new([string[]](Invoke-Psql "SELECT conname FROM pg_constraint WHERE connamespace = 'public'::regnamespace;"), [StringComparer]::Ordinal)
    Defaults = @{}
}
foreach ($row in @(Invoke-Psql "SELECT table_name || '.' || column_name || '|' || coalesce(column_default, '') FROM information_schema.columns WHERE table_schema = 'public' AND column_default IS NOT NULL;")) {
    $parts = $row.Split('|', 2)
    $catalog.Defaults[$parts[0]] = $parts[1]
}

function Test-SchoolUniqueEquivalent([string]$name) {
    $map = @{
        'area_name_key' = 'area_name_school_key'
        'activity_types_name_key' = 'activity_types_name_school_key'
    }
    if (-not $map.ContainsKey($name)) { return $false }
    $alt = $map[$name]
    if (-not $catalog.Indexes.Contains($alt)) { return $false }
    $def = @(Invoke-Psql "SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND indexname = '$alt';") -join ' '
    if (($def -match 'UNIQUE') -and ($def -match 'name') -and ($def -match 'school_id')) {
        $script:notedEquivalence[$name] = "$alt UNIQUE (name, school_id)"
        return $true
    }
    return $false
}

function Test-Present($req) {
    switch ($req.Kind) {
        'table' { return $catalog.Tables.Contains($req.Name) }
        'column' { return $catalog.Columns.Contains($req.Name) }
        'index' {
            if ($catalog.Indexes.Contains($req.Name)) { return $true }
            if ($req.Name -eq 'IX_shifts_school_id') {
                $same = @($catalog.Indexes | Where-Object { $_.ToLower() -eq 'ix_shifts_school_id' })
                if ($same.Count -gt 0) {
                    $script:notedEquivalence[$req.Name] = "$($same[0]) mismo indice, distinta capitalizacion"
                    return $true
                }
            }
            return (Test-SchoolUniqueEquivalent $req.Name)
        }
        'constraint' { return $catalog.Constraints.Contains($req.Name) }
        'default' {
            $value = $catalog.Defaults[$req.Name]
            return ($null -ne $value) -and ($value -match [regex]::Escape($req.Detail))
        }
        'data' { return $true }
        default { return $false }
    }
}

function Test-Superseded($req, $migrationId) {
    $later = @($drops | Where-Object { $_.Kind -eq $req.Kind -and $_.Name -eq $req.Name -and $_.MigrationId -gt $migrationId })
    if ($later.Count -eq 0) { return $false }
    $laterId = $later[0].MigrationId
    $surviving = @($reqs | Where-Object { $_.MigrationId -eq $laterId -and $_.Kind -in @('table','column','index','constraint') })
    if ($surviving.Count -eq 0) { return $false }
    foreach ($item in $surviving) {
        if (-not (Test-Present $item)) { return $false }
    }
    return $true
}

$script:notedEquivalence = @{}
$history = @(Invoke-Psql 'SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1;')
$dup = Invoke-Psql @"
SELECT count(*) FROM (
    SELECT student_id, academic_year_id
    FROM student_assignments
    WHERE is_active = true AND academic_year_id IS NOT NULL
    GROUP BY student_id, academic_year_id
    HAVING count(*) > 1
) d;
"@
$dupCount = [int](($dup -join '').Trim())
$indexDef = @(Invoke-Psql "SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND indexname = 'ux_student_assignments_student_year_active';")
$indexOk = ($indexDef.Count -gt 0) -and (($indexDef -join ' ') -match 'UNIQUE') -and (($indexDef -join ' ') -match 'is_active = true') -and (($indexDef -join ' ') -match 'academic_year_id IS NOT NULL')
$yearId = '20261206120000_AddEnrollmentYearGuard'
$yearInHistory = $history -contains $yearId

Write-Output "base=$Database modo=$Mode historial=$($history.Count) duplicados_activos=$dupCount indice_matricula_ok=$indexOk"
if ($indexDef.Count -gt 0) { Write-Output ("indice=" + ($indexDef -join ' ')) }

$blocked = $false
$stopped = $false
$toInsert = New-Object System.Collections.Generic.List[string]
$removeYear = $false

if ($yearInHistory -and -not $indexOk) {
    Write-Output "DIFERENCIA ${yearId}: la fila de historial existe y ux_student_assignments_student_year_active no tiene la definicion unica parcial esperada."
    $removeYear = $true
    if ($dupCount -gt 0) {
        Write-Output "BLOQUEO: hay $dupCount par(es) de matricula activa duplicada. No se elige cual queda activa y la base no queda reconciliada."
        $blocked = $true
    } else {
        Write-Output "El indice falta y no hay duplicados. La fila falsa se retira para que Entity Framework pueda crearlo."
    }
}

foreach ($id in $migrations) {
    if ($history -contains $id -and -not ($id -eq $yearId -and $removeYear)) { continue }
    if ($id -eq $yearId) {
        if ($dupCount -gt 0) {
            Write-Output "DETENIDO ${id}: duplicados sin resolver. No se registra la migracion."
            $blocked = $true
            $stopped = $true
            break
        }
        if (-not $indexOk) {
            Write-Output "PENDIENTE ${id}: el indice no existe y no hay duplicados. Lo crea dotnet ef database update; no se registra por adelantado."
            $stopped = $true
            break
        }
    }
    $missing = @()
    foreach ($req in @($reqs | Where-Object { $_.MigrationId -eq $id })) {
        if (Test-Present $req) { continue }
        if (Test-Superseded $req $id) {
            Write-Output "SUPERSEDIDO $($req.Kind) $($req.Name) en $id"
            continue
        }
        $missing += "$($req.Kind):$($req.Name)"
    }
    if ($missing.Count -gt 0) {
        Write-Output "DETENIDO ${id}: falta $($missing -join ', ')"
        $stopped = $true
        break
    }
    if ($history -contains $id) { continue }
    $toInsert.Add($id) | Out-Null
    Write-Output "REGISTRAR $id"
}

if ($Mode -eq 'Apply') {
    $sql = New-Object System.Text.StringBuilder
    [void]$sql.AppendLine('BEGIN;')
    if ($removeYear) {
        [void]$sql.AppendLine('DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" = ''20261206120000_AddEnrollmentYearGuard'' AND NOT EXISTS (SELECT 1 FROM pg_indexes WHERE schemaname = ''public'' AND indexname = ''ux_student_assignments_student_year_active'');')
    }
    foreach ($id in $toInsert) {
        $safe = $id.Replace("'", "''")
        [void]$sql.AppendLine("INSERT INTO ""__EFMigrationsHistory"" (""MigrationId"", ""ProductVersion"") VALUES ('$safe', '9.0.3') ON CONFLICT DO NOTHING;")
    }
    [void]$sql.AppendLine('COMMIT;')
    Invoke-Psql $sql.ToString() | Out-Null
    Write-Output "APPLY filas_retiradas=$([int]$removeYear) filas_insertadas=$($toInsert.Count)"
} else {
    Write-Output "DIAGNOSE filas_a_retirar=$([int]$removeYear) filas_a_insertar=$($toInsert.Count) sin_escritura"
}

$fingerprint = Invoke-Psql @"
SELECT md5(string_agg(sig, E'\n' ORDER BY sig)) FROM (
    SELECT table_name || '.' || column_name AS sig
    FROM information_schema.columns WHERE table_schema = 'public'
    UNION ALL
    SELECT indexname || ':' || indexdef FROM pg_indexes WHERE schemaname = 'public'
    UNION ALL
    SELECT conname FROM pg_constraint
) s;
"@
$historyNow = @(Invoke-Psql 'SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1;')
$historyHash = Invoke-Psql @'
SELECT md5(coalesce(string_agg(migration_id, chr(10) ORDER BY migration_id), ''))
FROM (SELECT "MigrationId" AS migration_id FROM "__EFMigrationsHistory") h;
'@
Write-Output ("esquema=" + ($fingerprint -join ''))
Write-Output ("historial_filas=$($historyNow.Count) historial_hash=" + ($historyHash -join ''))

foreach ($key in @($script:notedEquivalence.Keys | Sort-Object)) {
    Write-Output "EQUIVALENCIA $key = $($script:notedEquivalence[$key])"
}
if ($blocked) { exit 2 }
if ($stopped -or $removeYear) { exit 3 }
exit 0
