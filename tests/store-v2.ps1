param(
    [Parameter(Mandatory)] [string]$ApiDll,
    [string]$Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$api = (Resolve-Path -LiteralPath $ApiDll).Path
$root = Split-Path $PSScriptRoot
$folder = (New-Item -ItemType Directory -Path "$root/work/store-$([guid]::NewGuid())").FullName
$base = "http://127.0.0.1:$(Get-Random -Minimum 20100 -Maximum 48000)"
$priorDb = $env:ConnectionStrings__MiniMarket
$priorSettings = $env:StorageSettingsFile
$env:ConnectionStrings__MiniMarket = "Data Source=$folder/test.db"
$env:StorageSettingsFile = "$folder/settings.json"
$session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
function Invoke-Store([string]$path, $data = $null, [int]$status = 0, [string]$verb = 'POST') {
    $params = @{ Uri="$base/api/$path"; WebSession=$session; SkipHttpErrorCheck=$true; TimeoutSec=15 }
    if ($null -ne $data) {
        $params.Method = $verb
        $params.ContentType = 'application/json'
        $params.Body = ($data | ConvertTo-Json -Depth 8 -Compress)
    }
    $result = Invoke-WebRequest @params
    if (($status -and $result.StatusCode -ne $status) -or (!$status -and $result.StatusCode -ge 400)) {
        throw "$path $($result.StatusCode) $($result.Content)"
    }
    if ($result.Content) { return ($result.Content | ConvertFrom-Json -NoEnumerate) }
}
try {
    $server = Start-Process $Dotnet -ArgumentList @("`"$api`"", '--urls', $base) -WorkingDirectory "$root/src/MiniMarket.API" -WindowStyle Hidden -PassThru -RedirectStandardOutput "$folder/api.log" -RedirectStandardError "$folder/errors.log"
    for ($i=0; $i -lt 80; $i++) {
        try { $null = Invoke-RestMethod "$base/api/health" -TimeoutSec 1; break }
        catch { Start-Sleep -Milliseconds 250 }
    }
    $null = Invoke-Store products $null 401
    $user = @{name='Administrador';password=[guid]::NewGuid().ToString()}
    $clerk = @{name='Cajero';password=[guid]::NewGuid().ToString()}
    $null = Invoke-Store operators $user
    $null = Invoke-Store products $null 401
    $null = Invoke-Store 'session/login' $user
    $data = @{ name='Arroz'; category='Abarrotes'; code='00010'; byWeight=$true; salePrice=10; purchaseCost=4; stock=5; minimumStock=1; promoPercent=10; promoEnd='2099-12-31' }
    $p = Invoke-Store products $data
    $null = Invoke-Store 'shifts/open' @{amount=20}
    $null = Invoke-Store 'shifts/open' @{amount=20} 409
    $sale = @{items=@(@{productId=$p.id; quantity=0.5; price=9}); paymentMethod=4; walletKind='Plin'; amountReceived=5; card=1; wallet=1; discount=0.50; expectedTotal=4; requestId=[guid]::NewGuid()}
    $a = Invoke-Store sales $sale 201
    $b = Invoke-Store sales $sale 200
    if ($a.id -ne $b.id -or $a.change -ne 3 -or $a.cash -ne 2 -or $a.total -ne 4 -or (Invoke-Store "products/$($p.id)").stock -ne 4.5) { throw 'Venta duplicada o importe incorrecto.' }
    $stats = Invoke-Store 'statistics'
    if ($p.category -ne 'Abarrotes' -or $a.walletKind -ne 'Plin' -or $stats.stations[0].payments[2] -ne 1 -or
        $stats.stations[0].count -ne 1 -or ($stats.stations[0].today | Measure-Object -Sum).Sum -ne 4) { throw 'Categoría, Plin o estadísticas incorrectas.' }
    $summary = Invoke-Store 'insights?lead=3'
    if ($summary.value -ne 4 -or $summary.preview -match 'Arroz|Administrador') { throw 'Resumen local incorrecto.' }
    $null = Invoke-Store 'insights/ask' @{topic='ventas';preview=$summary.preview;consent=$false} 400
    $sale.wallet=2
    $null = Invoke-Store sales $sale 409
    $debt = Invoke-Store sales @{items=@(@{productId=$p.id; quantity=1.25}); paymentMethod=5; customer='Cliente prueba'}
    $null = Invoke-Store "debts/$($debt.id)/collect" @{amount=4}
    $null = Invoke-Store "debts/$($debt.id)/collect" @{amount=8} 400
    $null = Invoke-Store "sales/$($debt.id)/cancel" @{reason='Prueba'} 409
    $debts = Invoke-Store debts
    if ($debts[0].balance -ne 7.25 -or (Invoke-Store shifts).expected -ne 26) { throw 'El saldo no coincide.' }
    $null = Invoke-Store 'shifts/close' @{amount=26}
    if ((Invoke-Store shifts).history[0].expected -ne 26) { throw 'Turno incorrecto' }
    $null = Invoke-Store "sales/$($a.id)/cancel" @{reason='Prueba'}
    $after = (Invoke-Store 'statistics').stations[0]
    if ($after.count -ne 1 -or $after.payments[2] -ne 0 -or $after.payments[5] -ne 11.25 -or
        ($after.today | Measure-Object -Sum).Sum -ne 11.25) { throw 'Anulación o abono duplicado en estadísticas.' }
    $supplier = Invoke-Store suppliers @{name='Mayorista'}
    $null = Invoke-Store purchases @{supplierId=$supplier.id;productId=$p.id;cost=5;quantity=1.125;expiresOn='2099-05-01'}
    $data.stock=4.875
    $data.salePrice=12
    $data.previousStock=4.875
    $null = Invoke-Store "products/$($p.id)" $data 200 PUT
    if ((Invoke-Store prices)[0].newPrice -ne 12 -or (Invoke-Store purchases)[0].quantity -ne 1.125) { throw 'Fallo de compras o historial.' }
    $unit = Invoke-Store products @{name='Galletas';stock=5;salePrice=3}
    $null = Invoke-Store sales @{items=@(@{productId=$unit.id;quantity=0.5});paymentMethod=1;amountReceived=4} 400
    $null = Invoke-WebRequest "$base/api/reports/sales.xlsx" -WebSession $session -OutFile "$folder/ventas.xlsx"
    $null = Invoke-Store 'inventory/read' @{text='6 Agua';consent=$false} 400
    $null = Invoke-Store 'insights/chat' @{query='¿Qué falta?';data='Stock';consent=$false} 400
    $new = @{productId=0;previous=0;counted=3;byWeight=$false;create=@{name='Agua mineral 600 ml';code='555';price=2;cost=1;minimum=5;category='Bebidas'}}
    $old = @{productId=$unit.id;previous=4;counted=2;byWeight=$false}
    $batch = @{lines=@($new,$old);confirmed=$true;delivery=$true}
    $null = Invoke-Store 'inventory/count' $batch 409
    if ((Invoke-Store products).Count -ne 2) { throw 'No se revirtió el lote con stock desactualizado.' }
    $old.previous=5
    $commit = Invoke-Store 'inventory/count' $batch
    if ($commit.created -ne 1 -or $commit.updated -ne 1 -or (Invoke-Store "products/$($unit.id)").stock -ne 7) { throw 'Ingreso incorrecto.' }
    $null = Invoke-Store 'inventory/count' $batch 409
    $batch.lines=@(@{productId=$unit.id;previous=7;counted=4;byWeight=$false})
    $batch.delivery=$false
    $null = Invoke-Store 'inventory/count' $batch
    if ((Invoke-Store "products/$($unit.id)").stock -ne 4) {throw 'Conteo incorrecto.'}
    $low = (Invoke-Store 'insights?lead=4').plans | Where-Object code -eq '555'
    if ($low.status -ne 'low' -or $low.order -ne 2) {throw 'Reposición incorrecta.'}
    $null = Invoke-Store expenses @{description='No enviar detalle';category='Luz';amount=1.50;paymentMethod=1;note='Dato privado'}
    $productPlan = (Invoke-Store 'insights?lead=4').plans | Where-Object id -eq $p.id
    if ($productPlan.lastSupplier -ne 'Mayorista') {throw 'No se aplicó el último proveedor.'}
    $null = Invoke-WebRequest "$base/api/insights/order.xlsx?lead=4" -WebSession $session -OutFile "$folder/lista.xlsx"
    $zip = [IO.Compression.ZipFile]::OpenRead("$folder/lista.xlsx")
    try {
        $reader = [IO.StreamReader]::new($zip.GetEntry('xl/sharedStrings.xml').Open())
        $strings = $reader.ReadToEnd()
        $reader.Dispose()
        if ($strings -notmatch 'Agua mineral 600 ml' -or $strings -notmatch 'Lista de compras') {throw 'Lista de compras incompleta.'}
        $reader = [IO.StreamReader]::new($zip.GetEntry('xl/worksheets/sheet1.xml').Open())
        $xml = $reader.ReadToEnd()
        $reader.Dispose()
        if ($xml -notmatch 'ROUND\(G\d+\*H\d+,2\)') {throw 'Falta la fórmula de presupuesto.'}
    } finally { $zip.Dispose() }
    $brief = Invoke-Store 'insights/context' @{query='¿Qué falta hoy?';lead=4}
    $facts = $brief.data | ConvertFrom-Json -Depth 20
    if ($facts.inventarioActual.productosActivos -ne 3 -or $facts.inventarioActual.filasIncluidas -ne 3 -or
        $facts.ventas.importe -ne 11.25 -or $facts.ventas.anuladasExcluidas -ne 1 -or $facts.ventas.operaciones -ne 1 -or
        $facts.gastos.total -ne 1.50 -or $facts.fiados.saldoActual -ne 7.25 -or $facts.compras.proveedores[0].proveedor -ne 'Mayorista' -or
        $facts.cantidadTurnos -ne 1 -or $facts.cambiosPrecio -lt 1 -or
        $brief.data -match 'Administrador|Cliente prueba|No enviar detalle|Dato privado|PasswordHash') {throw "Error en el contexto de tienda. Activos $($facts.inventarioActual.productosActivos), ventas $($facts.ventas.importe), anuladas $($facts.ventas.anuladasExcluidas), gastos $($facts.gastos.total), saldo $($facts.fiados.saldoActual), turnos $($facts.cantidadTurnos), precios $($facts.cambiosPrecio)."}
    $null = Invoke-Store 'insights/chat' @{snapshot=$brief.snapshot;consent=$false} 400
    $null = Invoke-Store 'insights/context' @{query='fechas';from='2025-04-01';to='2025-03-01'} 400
    $yesterday = Invoke-Store 'insights/context' @{query='¿Y ayer?';history=@(@{question='Ventas';answer='Revisar el importe'})}
    $earlier = $yesterday.data | ConvertFrom-Json
    if($earlier.ventas.operaciones -ne 0 -or $earlier.conversacionAnterior[0].question -ne 'Ventas'){throw 'Error en la fecha o el hilo.'}
    $null = Invoke-Store 'insights/chat' @{snapshot=$brief.snapshot;consent=$true} 409
    $follow = Invoke-Store 'insights/context' @{query='¿Y en Yape?';history=@(@{question='¿Cuánto vendí ayer?';answer='Sin ventas';from=$earlier.desde;to=$earlier.hasta})}
    $matched = $follow.data | ConvertFrom-Json
    if ($matched.desde -ne $earlier.desde -or $matched.hasta -ne $earlier.hasta -or $matched.ventas.yape -ne 0){ throw 'Se perdió el periodo de la pregunta anterior.' }
    $month = (Invoke-Store 'insights/context' @{query='Gastos de febrero de 2024'}).data | ConvertFrom-Json
    if ($month.desde -ne '2024-02-01' -or $month.hasta -ne '2024-02-29'){throw 'Periodo de mes incorrecto.'}
    $range = Invoke-Store 'sales/history'
    if ($range.amount -ne 11.25 -or $range.valid -ne 1 -or $range.cancelled -ne 1 -or $range.total -ne 2) {throw 'Historial o totales incorrectos.'}
    $only = Invoke-Store 'sales/history?payment=Plin&state=void&q=Arroz&station=P0001'
    if ($only.total -ne 1 -or $only.amount -ne 0 -or $only.rows[0].id -ne $a.id) {throw 'Error al filtrar ventas anuladas.'}
    $null = Invoke-Store 'sales/history?from=2026-04-04&to=2026-02-02' $null 400
    $folderA = (New-Item -ItemType Directory -Path "$folder/main").FullName
    $folderB = (New-Item -ItemType Directory -Path "$folder/secondary").FullName
    $null = Invoke-Store 'settings/storage/folder' @{kind='backup';path=$folderA}
    $null = Invoke-Store 'settings/storage/folder' @{kind='secondary';path=$folderB}
    $copy = Invoke-Store 'settings/storage/backup' @{}
    $health = Invoke-Store 'settings/storage'
    if (!$health.databaseBytes -or !$health.backupBytes -or $health.overdue -or $health.secondaryMissing -or
        !(Test-Path -LiteralPath "$folderA/$($copy.name)") -or !(Test-Path -LiteralPath "$folderB/$($copy.name)")){throw 'No se aplicaron ambas rutas de respaldo.'}
    $null = Invoke-Store 'settings/storage/verify' @{name=$copy.name}
    $null = Invoke-Store 'settings/storage/verify' @{name='../test.db'} 400
    Rename-Item -LiteralPath $folderB -NewName 'secondary-offline'
    Set-Content -LiteralPath $folderB -Value 'unidad no disponible'
    $null = Invoke-Store 'settings/storage/backup' @{} 503
    $health = Invoke-Store 'settings/storage'
    if (!$health.secondaryMissing -or $health.backups.Count -lt 2){throw 'La segunda copia fallida no se detectó.'}
    Remove-Item -LiteralPath $folderB
    Rename-Item -LiteralPath "$folder/secondary-offline" -NewName 'secondary'
    Set-Content -LiteralPath "$folderA/minimarket-backup-invalid.db" -Value 'copia dañada'
    $null = Invoke-Store 'settings/storage/verify' @{name='minimarket-backup-invalid.db'} 400
    $null = Invoke-Store 'settings/storage/restore' @{name='minimarket-backup-invalid.db';confirmed=$true} 400
    if ((Invoke-Store 'settings/storage').pending) {throw 'Restauración incorrecta.'}
    $alerts = Invoke-Store 'alerts'
    if ($alerts.fast.tickets -ne 1 -or $alerts.fast.name -ne 'Arroz' -or $alerts.fast.quantity -ne 1.25){throw 'Las anulaciones deben excluirse de la rotación.'}
    if (!($alerts.items | Where-Object { $_.name -eq 'Agua mineral 600 ml' -and $_.stock -eq 3 })) {throw 'Falta el aviso de reposición.'}
    $null = Invoke-Store 'alerts/advice' @{consent=$false} 400
    $bulk = Invoke-Store products @{name='Producto de volumen';stock=150;minimumStock=5;salePrice=2;purchaseCost=1}
    for($i=0;$i -lt 103;$i++){
        $null=Invoke-Store sales @{items=@(@{productId=$bulk.id;quantity=1});paymentMethod=1;amountReceived=2;requestId=[guid]::NewGuid()}
    }
    $h=Invoke-Store 'sales/history?q=volumen&page=4'
    if($h.total -ne 103 -or $h.amount -ne 206 -or $h.pages -ne 4 -or $h.rows.Count -ne 13){throw 'El total del historial depende de la página.'}
    $null = Invoke-Store operators $clerk
    $null = Invoke-Store 'session/logout' @{}
    $null = Invoke-Store 'session/login' $clerk
    $newPin = (Get-Random -Minimum 100000 -Maximum 999999).ToString()
    $null = Invoke-Store 'session/password' @{current=$clerk.password;replacement=$newPin}
    $null = Invoke-Store 'session/logout' @{}
    $clerk.password=$newPin
    $null = Invoke-Store 'session/login' $clerk
    $null = Invoke-Store 'inventory/count' $batch 403
    $null = Invoke-Store 'gemini' $null 403
    $null = Invoke-Store 'insights/context' @{query='ventas'} 403
    $null = Invoke-Store 'insights/chat' @{} 403
    $null = Invoke-Store 'statistics' $null 403
    $null = Invoke-Store 'insights' $null 403
    $null = Invoke-Store 'insights/order.xlsx' $null 403
    $notice = Invoke-Store alerts
    if ($notice.fast.tickets -ne 103 -or ($notice | ConvertTo-Json -Depth 8) -match 'customer|purchaseCost|supplier|cashier|unitCost') {throw 'Avisos de caja incorrectos.'}
    $null = Invoke-Store 'alerts/advice' @{consent=$true} 403
    $null = Invoke-Store 'settings/storage/verify' @{name=$copy.name} 403
    $null = Invoke-Store 'sales/history'
    $null = Invoke-Store 'reports/summary' $null 403
    $null = Invoke-Store products $data 403
    if ((Invoke-Store products)[0].purchaseCost -ne 0) { throw 'El cajero recibió el costo.' }
    $null = Invoke-Store sales @{items=@(@{productId=$unit.id;quantity=1});paymentMethod=1;amountReceived=4} 201
    Write-Output 'OK: inventario asistido, conteo, conflictos, reposición, kg, mixtos, reintentos, historial de más de 100 ventas, respaldos, promociones, anulaciones, fiados, turnos, compras, Excel y permisos.'
}
finally {
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id }
    $env:ConnectionStrings__MiniMarket = $priorDb
    $env:StorageSettingsFile = $priorSettings
}
