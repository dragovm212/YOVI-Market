param(
    [string]$Dotnet = 'dotnet',
    [string]$LegacyDatabase,
    [switch]$StorageWorkflow,
    [switch]$StoreWorkflow
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$apiFolder = Join-Path $root 'src/MiniMarket.API'
$testFolder = (New-Item -ItemType Directory -Path (Join-Path $root "work/phase0-$([guid]::NewGuid().ToString('N'))") -Force).FullName
$build = Join-Path $testFolder 'build'
& $Dotnet build (Join-Path $apiFolder 'MiniMarket.API.csproj') --no-restore -o $build -m:1 -p:UseSharedCompilation=false
if ($LASTEXITCODE) { throw 'No se pudo compilar la API.' }

$database = Join-Path $testFolder 'test.db'
$priorConnection = $env:ConnectionStrings__MiniMarket
$priorStorageSettings = $env:StorageSettingsFile
$env:StorageSettingsFile = Join-Path $testFolder 'settings.json'
$port = Get-Random -Minimum 20000 -Maximum 50000
$origin = "http://127.0.0.1:$port"
$dll = Join-Path $build 'MiniMarket.API.dll'

function Start-TestApi([string]$databasePath) {
    $env:ConnectionStrings__MiniMarket = "Data Source=$databasePath"
    $process = Start-Process $Dotnet -ArgumentList "`"$dll`" --urls $origin" -WorkingDirectory $apiFolder -WindowStyle Hidden -PassThru
    for ($attempt = 0; $attempt -lt 50; $attempt++) {
        try {
            $null = Invoke-RestMethod "$origin/api/health" -TimeoutSec 1
            $script:web = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
            $account = @{name='Prueba';password=$script:testPassword} | ConvertTo-Json
            $state = Invoke-RestMethod "$origin/api/session" -WebSession $script:web
            if (!$state.configured) {
                $null = Invoke-RestMethod "$origin/api/operators" -Method Post -ContentType 'application/json' -Body $account -WebSession $script:web
            }
            $null = Invoke-RestMethod "$origin/api/session/login" -Method Post -ContentType 'application/json' -Body $account -WebSession $script:web
            $null = $client.DefaultRequestHeaders.Remove('Cookie')
            $client.DefaultRequestHeaders.Add('Cookie',$script:web.Cookies.GetCookieHeader([uri]$origin))
            return $process
        } catch {
            if ($process.HasExited) { break }
            Start-Sleep -Milliseconds 200
        }
    }
    if (!$process.HasExited) { Stop-Process -Id $process.Id }
    throw 'No inició la API de prueba.'
}

function Assert-Condition($condition, $message) {
    if (!$condition) { throw $message }
}

$api = $null
$testPassword = [guid]::NewGuid().ToString()
$client = [System.Net.Http.HttpClient]::new()
try {
    if ($LegacyDatabase) {
        Copy-Item -LiteralPath $LegacyDatabase -Destination $database
        $api = Start-TestApi $database
        Assert-Condition (@(Get-ChildItem $testFolder -Filter '*.pre-migration-*.db').Count -eq 1) 'No se guardó una copia de la base anterior.'
        $null = Invoke-RestMethod -WebSession $web "$origin/api/products"
        $null = Invoke-RestMethod -WebSession $web "$origin/api/sales"
        Stop-Process -Id $api.Id
        $api.WaitForExit()
        $database = Join-Path $testFolder 'fresh.db'
    }

    $api = Start-TestApi $database
    $productJson = @{name='Producto de prueba';salePrice=10;purchaseCost=4;stock=1;minimumStock=0} | ConvertTo-Json
    $product = Invoke-RestMethod -WebSession $web "$origin/api/products" -Method Post -ContentType 'application/json' -Body $productJson
    $saleJson = @{items=@(@{productId=$product.id;quantity=1});paymentMethod=1;amountReceived=20} | ConvertTo-Json -Depth 5
    $requests = 1..2 | ForEach-Object {
        $client.PostAsync("$origin/api/sales", [System.Net.Http.StringContent]::new($saleJson, [Text.Encoding]::UTF8, 'application/json'))
    }
    $responses = @($requests | ForEach-Object { $_.GetAwaiter().GetResult() })
    Assert-Condition (@($responses | Where-Object StatusCode -eq 'Created').Count -eq 1) 'Solo una venta debe registrarse.'
    $conflict = $responses | Where-Object StatusCode -eq 'Conflict'
    Assert-Condition ($conflict.Content.Headers.ContentType.MediaType -eq 'application/problem+json') 'El conflicto debe devolver ProblemDetails.'
    Assert-Condition ((Invoke-RestMethod -WebSession $web "$origin/api/products/$($product.id)").stock -eq 0) 'El stock final debe ser cero.'
    $sales = Invoke-RestMethod -WebSession $web "$origin/api/sales"
    Assert-Condition (@($sales).Count -eq 1 -and $sales[0].change -eq 10) 'La venta y el vuelto deben coincidir.'
    Assert-Condition ((Invoke-WebRequest -WebSession $web "$origin/api/sales").Content -match '"createdAtUtc":"[^"]+Z"') 'La fecha debe indicar UTC.'
    $backup = Get-ChildItem (Join-Path $testFolder 'backups') -Filter "minimarket-backup-*.db" | Select-Object -First 1
    Assert-Condition ($null -ne $backup) 'No se generó el respaldo diario.'

    if ($StoreWorkflow) {
        $preview = Invoke-RestMethod -WebSession $web "$origin/api/cash-closing"
        Assert-Condition ($preview.expected -eq 10 -and $null -eq $preview.counted) 'El cierre debe mostrar el efectivo de ventas.'
        $closure = Invoke-RestMethod -WebSession $web "$origin/api/cash-closing" -Method Post -ContentType 'application/json' -Body '{"counted":9}'
        Assert-Condition ($closure.expected -eq 10 -and $closure.difference -eq -1) 'La diferencia de cierre debe ser S/ -1.'
        $duplicateClosure = Invoke-WebRequest -WebSession $web "$origin/api/cash-closing" -Method Post -ContentType 'application/json' -Body '{"counted":10}' -SkipHttpErrorCheck
        Assert-Condition ($duplicateClosure.StatusCode -eq 409) 'Solo se permite un cierre por día.'
        $id = $sales[0].id
        $requests = 1..2 | ForEach-Object {
            $client.PostAsync("$origin/api/sales/$id/cancel",
                [System.Net.Http.StringContent]::new('{"reason":"Venta duplicada"}', [Text.Encoding]::UTF8, 'application/json'))
        }
        $responses = @($requests | ForEach-Object { $_.GetAwaiter().GetResult() })
        Assert-Condition (@($responses | Where-Object StatusCode -eq 'OK').Count -eq 1) 'Anulación duplicada.'
        Assert-Condition (@($responses | Where-Object StatusCode -eq 'Conflict').Count -eq 1) 'Se esperaba conflicto con la segunda anulación.'
        Assert-Condition ((Invoke-RestMethod -WebSession $web "$origin/api/products/$($product.id)").stock -eq 1) 'Stock restituido incorrectamente.'
        Assert-Condition ((Invoke-RestMethod -WebSession $web "$origin/api/sales/$id").cancellationReason -eq 'Venta duplicada') 'Falta el motivo.'
        Assert-Condition ((Invoke-RestMethod -WebSession $web "$origin/api/reports/summary").revenue -eq 0) 'La venta anulada aparece en el reporte.'

        function Test-ExcelImport([string]$name, [bool]$duplicate) {
            $file = Join-Path $testFolder "$name.xlsx"
            Invoke-WebRequest -WebSession $web "$origin/api/products/import-template.xlsx" -OutFile $file
            $zip = [IO.Compression.ZipFile]::Open($file, [IO.Compression.ZipArchiveMode]::Update)
            try {
                $sheet = $zip.GetEntry('xl/worksheets/sheet1.xml')
                $reader = [IO.StreamReader]::new($sheet.Open())
                try { [xml]$data = $reader.ReadToEnd() } finally { $reader.Dispose() }
                $rows = $data.DocumentElement.SelectSingleNode('*[local-name()="sheetData"]')
                $rowCount = if ($duplicate) {3} else {2}
                foreach ($row in 2..$rowCount) {
                    $xml = $data.CreateDocumentFragment()
                    $xml.InnerXml = "<row xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main' r='$row'><c r='A$row' t='inlineStr'><is><t>Producto XLSX $row</t></is></c><c r='B$row' t='inlineStr'><is><t>001</t></is></c><c r='C$row'><v>10</v></c><c r='D$row'><v>4</v></c><c r='E$row'><v>2</v></c><c r='F$row'><v>1</v></c></row>"
                    $null = $rows.AppendChild($xml)
                }
                $sheet.Delete()
                $writer = [IO.StreamWriter]::new($zip.CreateEntry('xl/worksheets/sheet1.xml').Open())
                try { $data.Save($writer) } finally { $writer.Dispose() }
            } finally { $zip.Dispose() }
            Invoke-WebRequest -WebSession $web "$origin/api/products/import" -Method Post -Form @{file=Get-Item $file} -SkipHttpErrorCheck
        }

        Assert-Condition ((Test-ExcelImport 'duplicados' $true).StatusCode -eq 400) 'El Excel duplicado debe rechazarse.'
        Assert-Condition (@(Invoke-RestMethod -WebSession $web "$origin/api/products").Count -eq 1) 'La importación fallida debe revertirse completa.'
        Assert-Condition ((Test-ExcelImport 'valido' $false).StatusCode -eq 200) 'No se importó la plantilla válida.'
        $imported = @((Invoke-RestMethod -WebSession $web "$origin/api/products") | Where-Object code -eq '001')
        Assert-Condition ($imported.Count -eq 1 -and $imported[0].stock -eq 2) 'El código y el stock del Excel deben conservarse.'
        'Pruebas de tienda correctas. Anulación concurrente, stock y Excel transaccional.'
        return
    }

    if ($StorageWorkflow) {
        $storage = "$origin/api/settings/storage"
        function Storage-Post([string]$route, $payload) {
            Invoke-RestMethod -WebSession $web "$storage/$route" -Method Post -ContentType 'application/json' -Body (ConvertTo-Json $payload)
        }
        $secondary = (New-Item -ItemType Directory -Path (Join-Path $testFolder 'usb')).FullName
        $main = (New-Item -ItemType Directory -Path (Join-Path $testFolder 'copies')).FullName
        $destination = (New-Item -ItemType Directory -Path (Join-Path $testFolder 'destination')).FullName
        $unsafe = (New-Item -ItemType Directory -Path (Join-Path $testFolder 'OneDrive')).FullName
        $invalid = Invoke-WebRequest -WebSession $web "$storage/folder" -Method Post -ContentType 'application/json' -Body (@{kind='database';path=$unsafe}|ConvertTo-Json) -SkipHttpErrorCheck
        Assert-Condition ($invalid.StatusCode -eq 400) 'La base debe rechazar carpetas sincronizadas conocidas.'
        $null = Storage-Post 'folder' @{kind='backup';path=$main}
        $null = Storage-Post 'folder' @{kind='secondary';path=$secondary}
        $null = Storage-Post 'folder' @{kind='database';path=$destination}
        Stop-Process -Id $api.Id
        $api.WaitForExit()
        $api = Start-TestApi $database
        $moved = Invoke-RestMethod -WebSession $web $storage
        Assert-Condition ((Split-Path $moved.databasePath) -eq $destination -and (Test-Path $database)) 'El cambio debe conservar el original.'
        Assert-Condition ($moved.backupDirectory -eq $main -and $moved.secondaryDirectory -eq $secondary) 'Las dos carpetas de respaldo deben persistir.'
        $saved = Storage-Post 'backup' @{}
        Assert-Condition ((Test-Path (Join-Path $main $saved.name)) -and (Test-Path (Join-Path $secondary $saved.name))) 'Falta la primera o segunda copia.'
        $productJson = @{name='Producto posterior al respaldo';salePrice=5;purchaseCost=2;stock=2;minimumStock=0} | ConvertTo-Json
        $null = Invoke-RestMethod -WebSession $web "$origin/api/products" -Method Post -ContentType 'application/json' -Body $productJson
        $unconfirmed = Invoke-WebRequest -WebSession $web "$storage/restore" -Method Post -ContentType 'application/json' -Body (@{name=$saved.name;confirmed=$false}|ConvertTo-Json) -SkipHttpErrorCheck
        Assert-Condition ($unconfirmed.StatusCode -eq 400) 'La restauración requiere confirmación.'
        $null = Storage-Post 'restore' @{name=$saved.name;confirmed=$true}
        Stop-Process -Id $api.Id
        $api.WaitForExit()
        $api = Start-TestApi $database
        $restored = Invoke-RestMethod -WebSession $web $storage
        $restoredProducts = @(Invoke-RestMethod -WebSession $web "$origin/api/products")
        Assert-Condition ($null -eq $restored.pending -and $restored.databasePath -ne $moved.databasePath) 'No se aplicó la restauración.'
        Assert-Condition ($restoredProducts.Count -eq 1 -and $restoredProducts[0].id -eq $product.id) 'El respaldo no recuperó los productos esperados.'
        Assert-Condition (@(Get-ChildItem $destination -Filter 'antes-de-restaurar-*.db').Count -eq 1) 'Falta una copia del estado previo.'
        'Pruebas de almacenamiento correctas. Traslado, respaldo doble y restauración con reinicio.'
        return
    }

    Stop-Process -Id $api.Id
    $api.WaitForExit()
    $recovery = Join-Path $testFolder 'recovered.db'
    Copy-Item -LiteralPath $backup.FullName -Destination $recovery
    $api = Start-TestApi $recovery
    $null = Invoke-RestMethod -WebSession $web "$origin/api/products"
    'Pruebas correctas. Venta, concurrencia, UTC, respaldo y apertura de una copia recuperada.'
} finally {
    if ($api -and !$api.HasExited) { Stop-Process -Id $api.Id }
    $client.Dispose()
    $env:ConnectionStrings__MiniMarket = $priorConnection
    $env:StorageSettingsFile = $priorStorageSettings
}

