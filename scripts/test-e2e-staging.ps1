<#
    E2E contra staging: cubre TODAS las funcionalidades nuevas del sprint.
    Login -> Proveedores (activityTypes) -> Clientes (documentType) ->
    Unidades CRUD -> Producto IBUA -> Venta con IBUA -> Stock bajo ->
    Resumen de caja (traduccion) -> PDF recibo -> Devolucion -> Limpieza.

    Ejecutar desde la VPS o desde cualquier maquina con acceso al puerto 18081.
#>

param(
    [string]$BaseUrl = "http://localhost:18081",
    [string]$TenantSlug = "mi-empresa",
    [string]$Email = "admin@miempresa.com",
    [string]$Password = "Admin1234"
)

$ErrorActionPreference = "Stop"

$script:Token = $null
$script:CashRegisterId = $null
$script:SessionId = $null
$script:UnitId = $null
$script:CategoryId = $null
$script:ProductId = $null
$script:SupplierId = $null
$script:SaleId = $null
$script:SaleNumber = $null
$script:CreatedUnitId = $null
$script:IvaTypeId = $null
$script:IbuaTypeId = $null

$script:Passed = 0
$script:Failed = 0
$script:Skipped = 0
$script:Results = [System.Collections.ArrayList]::new()

# ---------- Helpers ----------

function Get-AuthHeaders {
    return @{
        "X-Tenant-Slug" = $TenantSlug
        "Authorization"  = "Bearer $script:Token"
        "Content-Type"   = "application/json"
    }
}

function Assert-Test {
    param(
        [string]$Name,
        [bool]$Condition,
        [string]$Detail = ""
    )
    if ($Condition) {
        $script:Passed++
        [void]$script:Results.Add(@{ Name = $Name; Status = "PASS"; Detail = $Detail })
        Write-Host "  $([char]0x2705) $Name" -ForegroundColor Green
        if ($Detail) { Write-Host "     $Detail" -ForegroundColor DarkGray }
    }
    else {
        $script:Failed++
        [void]$script:Results.Add(@{ Name = $Name; Status = "FAIL"; Detail = $Detail })
        Write-Host "  $([char]0x274C) $Name" -ForegroundColor Red
        if ($Detail) { Write-Host "     $Detail" -ForegroundColor Yellow }
    }
}

function Invoke-Api {
    param(
        [string]$Method = "Get",
        [string]$Path,
        [object]$Body = $null,
        [switch]$RawResponse,
        [switch]$AllowError
    )
    $uri = "$BaseUrl$Path"
    $params = @{
        Uri     = $uri
        Method  = $Method
        Headers = (Get-AuthHeaders)
        ErrorAction = "Stop"
    }
    if ($Body) {
        $params.Body = ($Body | ConvertTo-Json -Depth 10)
    }
    try {
        $response = Invoke-RestMethod @params
        if ($RawResponse) { return $response }
        return $response
    }
    catch {
        if ($AllowError) { return $null }
        throw
    }
}

# ---------- 1. LOGIN ----------

function Test-Login {
    Write-Host "`n=== 1. LOGIN ===" -ForegroundColor Cyan

    try {
        $body = @{
            email      = $Email
            password   = $Password
            tenantSlug = $TenantSlug
        } | ConvertTo-Json

        $response = Invoke-RestMethod -Uri "$BaseUrl/api/auth/login" `
            -Method Post `
            -ContentType "application/json" `
            -Headers @{ "X-Tenant-Slug" = $TenantSlug } `
            -Body $body `
            -ErrorAction Stop

        $script:Token = $response.data.accessToken
        Assert-Test "Login exitoso" ($null -ne $script:Token) "Token obtenido"
        return $true
    }
    catch {
        Assert-Test "Login exitoso" $false $_.Exception.Message
        return $false
    }
}

# ---------- 2. SETUP: obtener IDs base ----------

function Test-Setup {
    Write-Host "`n=== 2. SETUP ===" -ForegroundColor Cyan

    # Categorias
    try {
        $cats = Invoke-Api -Path "/api/inventory/categories"
        $script:CategoryId = $cats.data[0].id
        Assert-Test "Obtener categorias" ($null -ne $script:CategoryId) "categoryId=$script:CategoryId"
    }
    catch { Assert-Test "Obtener categorias" $false $_.Exception.Message }

    # Unidades
    try {
        $units = Invoke-Api -Path "/api/inventory/units"
        $script:UnitId = $units.data[0].id
        Assert-Test "Obtener unidades" ($null -ne $script:UnitId) "unitId=$script:UnitId"
    }
    catch { Assert-Test "Obtener unidades" $false $_.Exception.Message }

    # Tax types (IVA e IBUA)
    try {
        $taxes = Invoke-Api -Path "/api/inventory/tax-types"
        $iva = $taxes.data | Where-Object { $_.name -match "(?i)iva" -or $_.code -eq "Iva" } | Select-Object -First 1
        $ibua = $taxes.data | Where-Object { $_.name -match "(?i)ibua" -or $_.code -eq "Ibua" } | Select-Object -First 1
        $script:IvaTypeId = $iva.id
        $script:IbuaTypeId = $ibua.id
        Assert-Test "Obtener IVA type" ($null -ne $script:IvaTypeId) "ivaTypeId=$script:IvaTypeId"
        Assert-Test "Obtener IBUA type" ($null -ne $script:IbuaTypeId) "ibuaTypeId=$script:IbuaTypeId"
    }
    catch { Assert-Test "Obtener tax types" $false $_.Exception.Message }

    # Caja por defecto
    try {
        $registers = Invoke-Api -Path "/api/cash-register"
        $defaultReg = $registers.data | Where-Object { $_.isDefault -eq $true } | Select-Object -First 1
        $script:CashRegisterId = $defaultReg.id
        Assert-Test "Caja por defecto" ($null -ne $script:CashRegisterId) "cashRegisterId=$script:CashRegisterId"
    }
    catch { Assert-Test "Caja por defecto" $false $_.Exception.Message }
}

# ---------- 3. PROVEEDORES (REQ-04: activityTypes) ----------

function Test-Suppliers {
    Write-Host "`n=== 3. PROVEEDORES (activityTypes) ===" -ForegroundColor Cyan

    $ts = Get-Date -Format "HHmmss"

    # Crear proveedor con activityTypes
    try {
        $body = @{
            name           = "Proveedor E2E $ts"
            documentType   = "NIT"
            documentNumber = "900$($ts)-1"
            contactName    = "Test Contact"
            phone          = "3001234567"
            email          = "test-$ts@e2e.com"
            activityTypes  = @("Electronica", "Repuestos")
        }
        $res = Invoke-Api -Method Post -Path "/api/suppliers" -Body $body
        $script:SupplierId = $res.data
        Assert-Test "Crear proveedor con activityTypes" ($null -ne $script:SupplierId) "id=$script:SupplierId"
    }
    catch { Assert-Test "Crear proveedor con activityTypes" $false $_.Exception.Message }

    # Verificar que activityTypes se persisten
    if ($script:SupplierId) {
        try {
            $sup = Invoke-Api -Path "/api/suppliers/$($script:SupplierId)"
            $at = $sup.data.activityTypes
            $hasTypes = ($at -is [array]) -and ($at.Count -eq 2)
            Assert-Test "activityTypes persisten en GET" $hasTypes "activityTypes=$($at -join ', ')"
        }
        catch { Assert-Test "activityTypes persisten en GET" $false $_.Exception.Message }
    }

    # Verificar que activityTypes aparecen en listado
    try {
        $list = Invoke-Api -Path "/api/suppliers"
        $found = $list.data | Where-Object { $_.id -eq $script:SupplierId } | Select-Object -First 1
        $hasInList = $found -and ($found.activityTypes -is [array])
        Assert-Test "activityTypes en listado" $hasInList
    }
    catch { Assert-Test "activityTypes en listado" $false $_.Exception.Message }
}

# ---------- 4. CLIENTES (REQ-05: documentType) ----------

function Test-Customers {
    Write-Host "`n=== 4. CLIENTES (documentType) ===" -ForegroundColor Cyan

    $ts = Get-Date -Format "HHmmss"

    # Crear cliente con documentType
    try {
        $body = @{
            name           = "Cliente E2E $ts"
            documentType   = "Cc"
            documentNumber = "10$($ts)01"
            email          = "cliente-$ts@e2e.com"
            phone          = "3109876543"
        }
        $res = Invoke-Api -Method Post -Path "/api/customers" -Body $body
        $custId = $res.data
        Assert-Test "Crear cliente con documentType" ($null -ne $custId) "id=$custId"
    }
    catch { Assert-Test "Crear cliente con documentType" $false $_.Exception.Message }

    # Verificar documentType en GET
    if ($custId) {
        try {
            $cust = Invoke-Api -Path "/api/customers/$custId"
            $hasDt = $cust.data.documentType -eq "Cc"
            Assert-Test "documentType=Cc en GET" $hasDt "documentType=$($cust.data.documentType)"
        }
        catch { Assert-Test "documentType=Cc en GET" $false $_.Exception.Message }

        # Actualizar a Nit
        try {
            $body = @{
                name           = "Cliente E2E $ts"
                documentType   = "Nit"
                documentNumber = "900$($ts)-0"
                email          = "cliente-$ts@e2e.com"
                phone          = "3109876543"
            }
            Invoke-Api -Method Put -Path "/api/customers/$custId" -Body $body | Out-Null
            $updated = Invoke-Api -Path "/api/customers/$custId"
            Assert-Test "Actualizar documentType a Nit" ($updated.data.documentType -eq "Nit")
        }
        catch { Assert-Test "Actualizar documentType a Nit" $false $_.Exception.Message }
    }
}

# ---------- 5. UNIDADES CRUD ----------

function Test-UnitsCrud {
    Write-Host "`n=== 5. UNIDADES CRUD ===" -ForegroundColor Cyan

    $ts = Get-Date -Format "HHmmss"

    # Crear unidad
    try {
        $body = @{ name = "Galon-$ts"; abbreviation = "gl$ts" }
        $res = Invoke-Api -Method Post -Path "/api/inventory/units" -Body $body
        $script:CreatedUnitId = $res.data
        Assert-Test "Crear unidad" ($null -ne $script:CreatedUnitId) "id=$script:CreatedUnitId"
    }
    catch { Assert-Test "Crear unidad" $false $_.Exception.Message }

    if ($script:CreatedUnitId) {
        # Verificar que aparece en listado
        try {
            $units = Invoke-Api -Path "/api/inventory/units"
            $found = $units.data | Where-Object { $_.id -eq $script:CreatedUnitId }
            Assert-Test "Unidad en listado" ($null -ne $found) "name=$($found.name)"
        }
        catch { Assert-Test "Unidad en listado" $false $_.Exception.Message }

        # Actualizar unidad
        try {
            $body = @{ name = "GalonUpd-$ts"; abbreviation = "gu$ts" }
            Invoke-Api -Method Put -Path "/api/inventory/units/$($script:CreatedUnitId)" -Body $body | Out-Null
            $updated = Invoke-Api -Path "/api/inventory/units"
            $upd = $updated.data | Where-Object { $_.id -eq $script:CreatedUnitId }
            Assert-Test "Actualizar unidad" ($upd.name -eq "GalonUpd-$ts") "name=$($upd.name)"
        }
        catch { Assert-Test "Actualizar unidad" $false $_.Exception.Message }

        # Toggle (desactivar)
        try {
            Invoke-Api -Method Patch -Path "/api/inventory/units/$($script:CreatedUnitId)/toggle" | Out-Null
            $allUnits = Invoke-Api -Path "/api/inventory/units?includeInactive=true"
            $toggled = $allUnits.data | Where-Object { $_.id -eq $script:CreatedUnitId }
            Assert-Test "Toggle unidad (desactivar)" ($toggled.isActive -eq $false)
        }
        catch { Assert-Test "Toggle unidad (desactivar)" $false $_.Exception.Message }

        # Verificar que no aparece sin includeInactive
        try {
            $activeOnly = Invoke-Api -Path "/api/inventory/units"
            $shouldBeGone = $activeOnly.data | Where-Object { $_.id -eq $script:CreatedUnitId }
            Assert-Test "Unidad oculta sin includeInactive" ($null -eq $shouldBeGone)
        }
        catch { Assert-Test "Unidad oculta sin includeInactive" $false $_.Exception.Message }

        # Toggle (reactivar)
        try {
            Invoke-Api -Method Patch -Path "/api/inventory/units/$($script:CreatedUnitId)/toggle" | Out-Null
            $reactivated = Invoke-Api -Path "/api/inventory/units"
            $back = $reactivated.data | Where-Object { $_.id -eq $script:CreatedUnitId }
            Assert-Test "Toggle unidad (reactivar)" ($back.isActive -eq $true)
        }
        catch { Assert-Test "Toggle unidad (reactivar)" $false $_.Exception.Message }

        # Duplicado debe fallar
        try {
            $body = @{ name = "GalonUpd-$ts"; abbreviation = "dup" }
            $dup = Invoke-Api -Method Post -Path "/api/inventory/units" -Body $body -AllowError
            Assert-Test "Nombre duplicado rechazado" ($null -eq $dup)
        }
        catch { Assert-Test "Nombre duplicado rechazado" $true "400 esperado" }
    }
}

# ---------- 6. PRODUCTO CON CAMPOS IBUA ----------

function Test-ProductIbua {
    Write-Host "`n=== 6. PRODUCTO IBUA ===" -ForegroundColor Cyan

    $ts = Get-Date -Format "HHmmss"

    if (-not $script:CategoryId -or -not $script:UnitId) {
        Assert-Test "Crear producto IBUA" $false "Falta categoryId o unitId del setup"
        return
    }

    $taxes = @()
    if ($script:IvaTypeId) { $taxes += @{ taxTypeId = $script:IvaTypeId; percentage = 19 } }
    if ($script:IbuaTypeId) { $taxes += @{ taxTypeId = $script:IbuaTypeId; percentage = 0 } }

    try {
        $body = @{
            sku                     = "BEBIDA-$ts"
            name                    = "Gaseosa E2E $ts"
            description             = "Gaseosa 350ml para test IBUA"
            price                   = 2500
            cost                    = 1200
            minStock                = 5
            categoryId              = $script:CategoryId
            unitId                  = $script:UnitId
            volumeInMl              = 350
            sugarGramsPerHundredMl  = 10.5
            taxes                   = $taxes
            initialStock            = 50
        }
        $res = Invoke-Api -Method Post -Path "/api/inventory/products" -Body $body
        $script:ProductId = $res.data
        Assert-Test "Crear producto IBUA" ($null -ne $script:ProductId) "id=$script:ProductId"
    }
    catch { Assert-Test "Crear producto IBUA" $false $_.Exception.Message }

    # Verificar campos IBUA en GET
    if ($script:ProductId) {
        try {
            $prod = Invoke-Api -Path "/api/inventory/products/$($script:ProductId)"
            $p = $prod.data
            $hasVol = $p.volumeInMl -eq 350
            $hasSugar = $p.sugarGramsPerHundredMl -eq 10.5
            Assert-Test "volumeInMl en GET" $hasVol "volumeInMl=$($p.volumeInMl)"
            Assert-Test "sugarGramsPerHundredMl en GET" $hasSugar "sugar=$($p.sugarGramsPerHundredMl)"
        }
        catch { Assert-Test "Campos IBUA en GET" $false $_.Exception.Message }
    }
}

# ---------- 7. CAJA: ABRIR SESION ----------

function Test-CashSession {
    Write-Host "`n=== 7. SESION DE CAJA ===" -ForegroundColor Cyan

    if (-not $script:CashRegisterId) {
        Assert-Test "Abrir sesion de caja" $false "No se obtuvo caja por defecto"
        return
    }

    try {
        $body = @{
            cashRegisterId = $script:CashRegisterId
            initialAmount  = 100000
        }
        $res = Invoke-Api -Method Post -Path "/api/cash-register/sessions/open" -Body $body
        $script:SessionId = $res.data.sessionId
        Assert-Test "Abrir sesion de caja" ($null -ne $script:SessionId) "sessionId=$script:SessionId"
    }
    catch { Assert-Test "Abrir sesion de caja" $false $_.Exception.Message }
}

# ---------- 8. VENTA CON IBUA + customerPhone ----------

function Test-SaleWithIbua {
    Write-Host "`n=== 8. VENTA CON IBUA ===" -ForegroundColor Cyan

    if (-not $script:ProductId -or -not $script:CashRegisterId) {
        Assert-Test "Venta con IBUA" $false "Falta productId o cashRegisterId"
        return
    }

    try {
        $body = @{
            items = @(
                @{
                    productId = $script:ProductId
                    quantity  = 3
                }
            )
            payments = @(
                @{
                    method        = 0  # Cash
                    amount        = 50000
                    amountTendered = 50000
                }
            )
            cashRegisterId         = $script:CashRegisterId
            customerName           = "Consumidor E2E"
            customerPhone          = "3001112233"
            customerDocumentType   = "Cc"
            customerDocumentNumber = "1234567890"
            notes                  = "Venta E2E con IBUA"
        }
        $res = Invoke-Api -Method Post -Path "/api/sales" -Body $body
        $script:SaleId = $res.data.saleId
        $script:SaleNumber = $res.data.saleNumber
        $total = $res.data.total

        Assert-Test "Venta procesada" ($null -ne $script:SaleId) "saleNumber=$script:SaleNumber, total=$total"

        # Verificar que el total incluye IBUA (precio 2500 * 3 = 7500 bruto; con IVA 19% e IBUA deberia ser > 7500)
        # IBUA por unidad = (350/100) * 55 = 192.50 -> 3 uds = 577.50
        Assert-Test "Total incluye impuestos" ($total -gt 7500) "total=$total (>7500 base)"
    }
    catch { Assert-Test "Venta con IBUA" $false $_.Exception.Message }

    # Tax summary de la venta
    if ($script:SaleId) {
        try {
            $taxSum = Invoke-Api -Path "/api/sales/$($script:SaleId)/tax-summary"
            $ibuaLine = $taxSum.data | Where-Object { $_.taxTypeName -match "(?i)ibua" } | Select-Object -First 1
            Assert-Test "IBUA en tax-summary" ($null -ne $ibuaLine) "ibuaAmount=$($ibuaLine.amount)"
        }
        catch { Assert-Test "IBUA en tax-summary" $false $_.Exception.Message }
    }
}

# ---------- 9. STOCK BAJO (REQ-06) ----------

function Test-LowStock {
    Write-Host "`n=== 9. REPORTE STOCK BAJO ===" -ForegroundColor Cyan

    try {
        $res = Invoke-Api -Path "/api/reports/low-stock-products"
        Assert-Test "GET low-stock-products" ($res.success -eq $true) "count=$($res.data.Count)"
    }
    catch { Assert-Test "GET low-stock-products" $false $_.Exception.Message }
}

# ---------- 10. PDF RECIBO (REQ-07) ----------

function Test-Receipt {
    Write-Host "`n=== 10. PDF RECIBO ===" -ForegroundColor Cyan

    if (-not $script:SaleId) {
        Assert-Test "Obtener PDF" $false "No hay venta"
        return
    }

    try {
        $outFile = Join-Path ([System.IO.Path]::GetTempPath()) "e2e-receipt-$($script:SaleNumber).pdf"

        Invoke-WebRequest -Uri "$BaseUrl/api/sales/$($script:SaleId)/receipt" `
            -Method Get `
            -Headers @{
                "X-Tenant-Slug" = $TenantSlug
                "Authorization" = "Bearer $script:Token"
            } `
            -OutFile $outFile `
            -ErrorAction Stop | Out-Null

        $fileExists = Test-Path $outFile
        $fileSize = if ($fileExists) { (Get-Item $outFile).Length } else { 0 }
        Assert-Test "PDF recibo descargado" ($fileExists -and $fileSize -gt 500) "size=${fileSize}B -> $outFile"
    }
    catch { Assert-Test "PDF recibo descargado" $false $_.Exception.Message }
}

# ---------- 11. RESUMEN DE CAJA (REQ-08: traduccion) ----------

function Test-CashSessionSummary {
    Write-Host "`n=== 11. RESUMEN DE CAJA (traduccion) ===" -ForegroundColor Cyan

    if (-not $script:SessionId) {
        Assert-Test "Resumen de caja" $false "No hay sesion abierta"
        return
    }

    try {
        $summary = Invoke-Api -Path "/api/cash-register/sessions/$($script:SessionId)/summary"
        $movements = $summary.data.movements
        Assert-Test "Resumen de caja OK" ($null -ne $summary.data)

        if ($movements -and $movements.Count -gt 0) {
            $cashSaleEntry = $movements | Where-Object { $_.type -match "(?i)venta en efectivo|cash" } | Select-Object -First 1
            $openingEntry = $movements | Where-Object { $_.type -match "(?i)monto de apertura|manual" } | Select-Object -First 1
            # Al menos el monto de apertura deberia estar traducido
            $isTranslated = ($openingEntry -and $openingEntry.type -eq "Monto de apertura") -or
                            ($cashSaleEntry -and $cashSaleEntry.type -eq "Venta en efectivo")
            Assert-Test "Movimientos traducidos al espanol" $isTranslated "types=$($movements | ForEach-Object { $_.type } | Select-Object -Unique)"
        }
        else {
            Assert-Test "Movimientos en resumen" $false "Sin movimientos"
        }
    }
    catch { Assert-Test "Resumen de caja" $false $_.Exception.Message }
}

# ---------- 12. HISTORIAL DE VENTAS ----------

function Test-SalesHistory {
    Write-Host "`n=== 12. HISTORIAL DE VENTAS ===" -ForegroundColor Cyan

    try {
        $res = Invoke-Api -Path "/api/sales?page=1&pageSize=5"
        $found = $res.data.items | Where-Object { $_.saleNumber -eq $script:SaleNumber } | Select-Object -First 1
        Assert-Test "Venta en historial" ($null -ne $found) "status=$($found.status)"
    }
    catch { Assert-Test "Venta en historial" $false $_.Exception.Message }
}

# ---------- 13. DEVOLUCION ----------

function Test-Return {
    Write-Host "`n=== 13. DEVOLUCION ===" -ForegroundColor Cyan

    if (-not $script:SaleId) {
        Assert-Test "Devolucion" $false "No hay venta"
        return
    }

    try {
        $body = @{ reason = "Test E2E - devolucion automatizada" }
        Invoke-Api -Method Post -Path "/api/sales/$($script:SaleId)/return" -Body $body | Out-Null
        Assert-Test "Devolucion procesada" $true
    }
    catch { Assert-Test "Devolucion procesada" $false $_.Exception.Message }

    # Verificar stock restaurado (50 original - 3 vendidas + 3 devueltas = 50)
    if ($script:ProductId) {
        try {
            $prod = Invoke-Api -Path "/api/inventory/products/$($script:ProductId)"
            $stock = $prod.data.stock
            Assert-Test "Stock restaurado tras devolucion" ($stock -eq 50) "stock=$stock (esperado=50)"
        }
        catch { Assert-Test "Stock restaurado" $false $_.Exception.Message }
    }
}

# ---------- 14. CERRAR SESION DE CAJA ----------

function Test-CloseCashSession {
    Write-Host "`n=== 14. CERRAR SESION DE CAJA ===" -ForegroundColor Cyan

    if (-not $script:SessionId) {
        Assert-Test "Cerrar sesion" $false "No hay sesion"
        return
    }

    try {
        $body = @{ observations = "Cierre E2E automatizado" }
        Invoke-Api -Method Post -Path "/api/cash-register/sessions/$($script:SessionId)/close" -Body $body | Out-Null
        Assert-Test "Sesion de caja cerrada" $true
    }
    catch { Assert-Test "Sesion de caja cerrada" $false $_.Exception.Message }
}

# ---------- 15. CAJAS REGISTRADORAS CRUD ----------

function Test-CashRegisterCrud {
    Write-Host "`n=== 15. CAJAS REGISTRADORAS CRUD ===" -ForegroundColor Cyan

    $ts = Get-Date -Format "HHmmss"

    # Crear caja
    try {
        $body = @{
            name        = "Caja E2E $ts"
            description = "Caja de prueba automatizada"
        }
        $res = Invoke-Api -Method Post -Path "/api/cash-register" -Body $body
        $newRegId = $res.data
        Assert-Test "Crear caja registradora" ($null -ne $newRegId) "id=$newRegId"
    }
    catch { Assert-Test "Crear caja registradora" $false $_.Exception.Message }

    if ($newRegId) {
        # Editar
        try {
            $body = @{
                name        = "Caja E2E Upd $ts"
                description = "Caja editada"
            }
            Invoke-Api -Method Put -Path "/api/cash-register/$newRegId" -Body $body | Out-Null
            Assert-Test "Editar caja registradora" $true
        }
        catch { Assert-Test "Editar caja registradora" $false $_.Exception.Message }

        # Toggle (desactivar)
        try {
            Invoke-Api -Method Patch -Path "/api/cash-register/$newRegId/toggle" | Out-Null
            Assert-Test "Toggle caja (desactivar)" $true
        }
        catch { Assert-Test "Toggle caja (desactivar)" $false $_.Exception.Message }
    }
}

# ---------- 16. REPORTES ----------

function Test-Reports {
    Write-Host "`n=== 16. REPORTES ===" -ForegroundColor Cyan

    $today = Get-Date -Format "yyyy-MM-dd"

    try {
        $res = Invoke-Api -Path "/api/reports/sales-summary?from=$today&to=$today"
        Assert-Test "Resumen de ventas" ($res.success -eq $true)
    }
    catch { Assert-Test "Resumen de ventas" $false $_.Exception.Message }

    try {
        $res = Invoke-Api -Path "/api/reports/cash-flow?from=$today&to=$today"
        Assert-Test "Flujo de caja" ($res.success -eq $true)
    }
    catch { Assert-Test "Flujo de caja" $false $_.Exception.Message }

    try {
        $res = Invoke-Api -Path "/api/reports/inventory-summary"
        Assert-Test "Resumen de inventario" ($res.success -eq $true)
    }
    catch { Assert-Test "Resumen de inventario" $false $_.Exception.Message }
}

# ---------- RESUMEN ----------

function Show-Summary {
    Write-Host "`n" -NoNewline
    Write-Host ("=" * 50) -ForegroundColor Cyan
    Write-Host "  RESULTADO E2E STAGING" -ForegroundColor Cyan
    Write-Host ("=" * 50) -ForegroundColor Cyan
    Write-Host "  Passed:  $script:Passed" -ForegroundColor Green
    Write-Host "  Failed:  $script:Failed" -ForegroundColor $(if ($script:Failed -gt 0) { "Red" } else { "Green" })
    Write-Host "  Total:   $($script:Passed + $script:Failed)" -ForegroundColor White
    Write-Host ("=" * 50) -ForegroundColor Cyan

    if ($script:Failed -gt 0) {
        Write-Host "`n  Fallos:" -ForegroundColor Red
        $script:Results | Where-Object { $_.Status -eq "FAIL" } | ForEach-Object {
            Write-Host "    - $($_.Name): $($_.Detail)" -ForegroundColor Red
        }
    }

    Write-Host ""
}

# ---------- FLUJO PRINCIPAL ----------

Write-Host "=== E2E STAGING - AXON POS ===" -ForegroundColor Cyan
Write-Host "URL:    $BaseUrl"
Write-Host "Tenant: $TenantSlug"
Write-Host "Email:  $Email"
Write-Host "Fecha:  $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')`n"

$loginOk = Test-Login
if (-not $loginOk) {
    Show-Summary
    exit 1
}

Test-Setup
Test-Suppliers
Test-Customers
Test-UnitsCrud
Test-ProductIbua
Test-CashSession
Test-SaleWithIbua
Test-LowStock
Test-Receipt
Test-CashSessionSummary
Test-SalesHistory
Test-Return
Test-CloseCashSession
Test-CashRegisterCrud
Test-Reports

Show-Summary

if ($script:Failed -gt 0) { exit 1 }
