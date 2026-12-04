#!/usr/bin/env bash
# E2E contra staging: cubre TODAS las funcionalidades del sprint.
# Ejecutar en la VPS: bash scripts/test-e2e-staging.sh
set -uo pipefail

BASE_URL="${1:-http://localhost:18081}"
TENANT_SLUG="${2:-mi-empresa}"
EMAIL="${3:-admin@miempresa.com}"
PASSWORD="${4:-Admin1234}"

TOKEN=""
USER_ID=""
CASH_REGISTER_ID=""
SESSION_ID=""
UNIT_ID=""
CATEGORY_ID=""
PRODUCT_ID=""
SUPPLIER_ID=""
SALE_ID=""
SALE_NUMBER=""
CREATED_UNIT_ID=""
IVA_TYPE_ID=""
IBUA_TYPE_ID=""

PASSED=0
FAILED=0
FAIL_LIST=""

# ---------- Helpers ----------

pass() {
    PASSED=$((PASSED + 1))
    echo "  ✅ $1"
    [ -n "${2:-}" ] && echo "     $2"
}

fail() {
    FAILED=$((FAILED + 1))
    FAIL_LIST="${FAIL_LIST}\n    - $1: ${2:-}"
    echo "  ❌ $1"
    [ -n "${2:-}" ] && echo "     $2"
}

assert_test() {
    local name="$1" condition="$2" detail="${3:-}"
    if [ "$condition" = "true" ]; then
        pass "$name" "$detail"
    else
        fail "$name" "$detail"
    fi
}

api() {
    local method="$1" path="$2" body="${3:-}"
    local url="${BASE_URL}${path}"
    local args=(-s -w "\n%{http_code}" -X "$method"
        -H "Content-Type: application/json"
        -H "X-Tenant-Slug: $TENANT_SLUG")
    [ -n "$TOKEN" ] && args+=(-H "Authorization: Bearer $TOKEN")
    [ -n "$body" ] && args+=(-d "$body")
    curl "${args[@]}" "$url" || true
}

api_status() {
    local response="$1"
    echo "$response" | tail -n1
}

api_body() {
    local response="$1"
    echo "$response" | sed '$d'
}

jq_val() {
    local body="$1"; shift
    echo "$body" | jq -r "$@" 2>/dev/null || echo ""
}

# ---------- 1. LOGIN ----------

test_login() {
    echo ""
    echo "=== 1. LOGIN ==="

    local body
    body=$(jq -n --arg e "$EMAIL" --arg p "$PASSWORD" --arg t "$TENANT_SLUG" \
        '{email:$e, password:$p, tenantSlug:$t}')

    local resp
    resp=$(curl -s -w "\n%{http_code}" -X POST \
        -H "Content-Type: application/json" \
        -H "X-Tenant-Slug: $TENANT_SLUG" \
        -d "$body" \
        "${BASE_URL}/api/auth/login")

    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")

    if [ "$status" = "200" ]; then
        TOKEN=$(jq_val "$rbody" '.data.accessToken')
        USER_ID=$(jq_val "$rbody" '.data.userId')
        if [ -n "$TOKEN" ] && [ "$TOKEN" != "null" ]; then
            pass "Login exitoso" "Token obtenido, userId=$USER_ID"
            return 0
        fi
    fi
    fail "Login exitoso" "HTTP $status - $(echo "$rbody" | head -c 200)"
    return 1
}

# ---------- 2. SETUP ----------

test_setup() {
    echo ""
    echo "=== 2. SETUP ==="

    # Categorias
    local resp
    resp=$(api GET "/api/inventory/categories")
    local body
    body=$(api_body "$resp")
    CATEGORY_ID=$(jq_val "$body" '.data[0].id')
    assert_test "Obtener categorias" "$([ -n "$CATEGORY_ID" ] && [ "$CATEGORY_ID" != "null" ] && echo true || echo false)" "categoryId=$CATEGORY_ID"

    # Unidades
    resp=$(api GET "/api/inventory/units")
    body=$(api_body "$resp")
    UNIT_ID=$(jq_val "$body" '.data[0].id')
    assert_test "Obtener unidades" "$([ -n "$UNIT_ID" ] && [ "$UNIT_ID" != "null" ] && echo true || echo false)" "unitId=$UNIT_ID"

    # Tax types
    resp=$(api GET "/api/inventory/tax-types")
    body=$(api_body "$resp")
    IVA_TYPE_ID=$(jq_val "$body" '[.data[] | select(.code=="Iva" or (.name | test("iva";"i")))][0].id')
    IBUA_TYPE_ID=$(jq_val "$body" '[.data[] | select(.code=="Ibua" or (.name | test("ibua";"i")))][0].id')
    assert_test "Obtener IVA type" "$([ -n "$IVA_TYPE_ID" ] && [ "$IVA_TYPE_ID" != "null" ] && echo true || echo false)" "ivaTypeId=$IVA_TYPE_ID"
    assert_test "Obtener IBUA type" "$([ -n "$IBUA_TYPE_ID" ] && [ "$IBUA_TYPE_ID" != "null" ] && echo true || echo false)" "ibuaTypeId=$IBUA_TYPE_ID"

    # Caja por defecto (o primera activa como fallback)
    resp=$(api GET "/api/cash-register")
    body=$(api_body "$resp")
    CASH_REGISTER_ID=$(jq_val "$body" '[.data[] | select(.isDefault==true)][0].id')
    if [ -z "$CASH_REGISTER_ID" ] || [ "$CASH_REGISTER_ID" = "null" ]; then
        CASH_REGISTER_ID=$(jq_val "$body" '[.data[] | select(.isActive==true)][0].id')
    fi
    if [ -z "$CASH_REGISTER_ID" ] || [ "$CASH_REGISTER_ID" = "null" ]; then
        CASH_REGISTER_ID=$(jq_val "$body" '.data[0].id')
    fi
    assert_test "Caja por defecto" "$([ -n "$CASH_REGISTER_ID" ] && [ "$CASH_REGISTER_ID" != "null" ] && echo true || echo false)" "cashRegisterId=$CASH_REGISTER_ID"
}

# ---------- 3. PROVEEDORES (REQ-04) ----------

test_suppliers() {
    echo ""
    echo "=== 3. PROVEEDORES (activityTypes) ==="

    local ts
    ts=$(date +%H%M%S)

    local body
    body=$(jq -n --arg n "Proveedor E2E $ts" --arg dn "900${ts}-1" --arg em "test-${ts}@e2e.com" \
        '{name:$n, documentType:"NIT", documentNumber:$dn, contactName:"Test Contact",
          phone:"3001234567", email:$em, activityTypes:["Electronica","Repuestos"]}')

    local resp
    resp=$(api POST "/api/suppliers" "$body")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    SUPPLIER_ID=$(jq_val "$rbody" '.data')

    assert_test "Crear proveedor con activityTypes" \
        "$([ "$status" = "201" ] || [ "$status" = "200" ] && [ -n "$SUPPLIER_ID" ] && [ "$SUPPLIER_ID" != "null" ] && echo true || echo false)" \
        "id=$SUPPLIER_ID"

    # Verificar en GET by id
    if [ -n "$SUPPLIER_ID" ] && [ "$SUPPLIER_ID" != "null" ]; then
        resp=$(api GET "/api/suppliers/$SUPPLIER_ID")
        rbody=$(api_body "$resp")
        local atCount
        atCount=$(jq_val "$rbody" '.data.activityTypes | length')
        assert_test "activityTypes persisten en GET" "$([ "$atCount" = "2" ] && echo true || echo false)" "count=$atCount"
    fi

    # Verificar en listado
    resp=$(api GET "/api/suppliers")
    rbody=$(api_body "$resp")
    local inList
    inList=$(jq_val "$rbody" --arg id "$SUPPLIER_ID" '[.data[] | select(.id==$id)] | length')
    assert_test "activityTypes en listado" "$([ "$inList" -ge 1 ] 2>/dev/null && echo true || echo false)"
}

# ---------- 4. CLIENTES (REQ-05) ----------

test_customers() {
    echo ""
    echo "=== 4. CLIENTES (documentType) ==="

    local ts
    ts=$(date +%H%M%S)

    local body
    body=$(jq -n --arg n "Cliente E2E $ts" --arg dn "10${ts}01" --arg em "cliente-${ts}@e2e.com" \
        '{name:$n, documentType:"Cc", documentNumber:$dn, email:$em, phone:"3109876543"}')

    local resp
    resp=$(api POST "/api/customers" "$body")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    local custId
    custId=$(jq_val "$rbody" '.data')

    assert_test "Crear cliente con documentType" \
        "$([ "$status" = "201" ] || [ "$status" = "200" ] && [ -n "$custId" ] && [ "$custId" != "null" ] && echo true || echo false)" \
        "id=$custId"

    if [ -n "$custId" ] && [ "$custId" != "null" ]; then
        # Verificar documentType
        resp=$(api GET "/api/customers/$custId")
        rbody=$(api_body "$resp")
        local dt
        dt=$(jq_val "$rbody" '.data.documentType')
        assert_test "documentType=Cc en GET" "$([ "$dt" = "Cc" ] && echo true || echo false)" "documentType=$dt"

        # Actualizar a Nit
        body=$(jq -n --arg n "Cliente E2E $ts" --arg dn "900${ts}-0" --arg em "cliente-${ts}@e2e.com" \
            '{name:$n, documentType:"Nit", documentNumber:$dn, email:$em, phone:"3109876543"}')
        resp=$(api PUT "/api/customers/$custId" "$body")
        status=$(api_status "$resp")

        resp=$(api GET "/api/customers/$custId")
        rbody=$(api_body "$resp")
        dt=$(jq_val "$rbody" '.data.documentType')
        assert_test "Actualizar documentType a Nit" "$([ "$dt" = "Nit" ] && echo true || echo false)" "documentType=$dt"
    fi
}

# ---------- 5. UNIDADES CRUD ----------

test_units_crud() {
    echo ""
    echo "=== 5. UNIDADES CRUD ==="

    local ts
    ts=$(date +%H%M%S)

    # Crear
    local body
    body=$(jq -n --arg n "Galon-$ts" --arg a "gl$ts" '{name:$n, abbreviation:$a}')
    local resp
    resp=$(api POST "/api/inventory/units" "$body")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    CREATED_UNIT_ID=$(jq_val "$rbody" '.data')
    assert_test "Crear unidad" \
        "$([ "$status" = "201" ] || [ "$status" = "200" ] && [ -n "$CREATED_UNIT_ID" ] && [ "$CREATED_UNIT_ID" != "null" ] && echo true || echo false)" \
        "id=$CREATED_UNIT_ID"

    if [ -n "$CREATED_UNIT_ID" ] && [ "$CREATED_UNIT_ID" != "null" ]; then
        # Verificar en listado
        resp=$(api GET "/api/inventory/units")
        rbody=$(api_body "$resp")
        local found
        found=$(jq_val "$rbody" --arg id "$CREATED_UNIT_ID" '[.data[] | select(.id==$id)] | length')
        assert_test "Unidad en listado" "$([ "$found" -ge 1 ] 2>/dev/null && echo true || echo false)"

        # Actualizar
        body=$(jq -n --arg n "GalonUpd-$ts" --arg a "gu$ts" '{name:$n, abbreviation:$a}')
        api PUT "/api/inventory/units/$CREATED_UNIT_ID" "$body" > /dev/null
        resp=$(api GET "/api/inventory/units")
        rbody=$(api_body "$resp")
        local updName
        updName=$(jq_val "$rbody" --arg id "$CREATED_UNIT_ID" '[.data[] | select(.id==$id)][0].name')
        assert_test "Actualizar unidad" "$([ "$updName" = "GalonUpd-$ts" ] && echo true || echo false)" "name=$updName"

        # Toggle desactivar
        api PATCH "/api/inventory/units/$CREATED_UNIT_ID/toggle" > /dev/null
        resp=$(api GET "/api/inventory/units?includeInactive=true")
        rbody=$(api_body "$resp")
        local isActive
        isActive=$(jq_val "$rbody" --arg id "$CREATED_UNIT_ID" '[.data[] | select(.id==$id)][0].isActive')
        assert_test "Toggle unidad (desactivar)" "$([ "$isActive" = "false" ] && echo true || echo false)"

        # No aparece sin includeInactive
        resp=$(api GET "/api/inventory/units")
        rbody=$(api_body "$resp")
        found=$(jq_val "$rbody" --arg id "$CREATED_UNIT_ID" '[.data[] | select(.id==$id)] | length')
        assert_test "Unidad oculta sin includeInactive" "$([ "$found" = "0" ] && echo true || echo false)"

        # Toggle reactivar
        api PATCH "/api/inventory/units/$CREATED_UNIT_ID/toggle" > /dev/null
        resp=$(api GET "/api/inventory/units")
        rbody=$(api_body "$resp")
        isActive=$(jq_val "$rbody" --arg id "$CREATED_UNIT_ID" '[.data[] | select(.id==$id)][0].isActive')
        assert_test "Toggle unidad (reactivar)" "$([ "$isActive" = "true" ] && echo true || echo false)"

        # Duplicado debe fallar
        body=$(jq -n --arg n "GalonUpd-$ts" '{name:$n, abbreviation:"dup"}')
        resp=$(api POST "/api/inventory/units" "$body")
        status=$(api_status "$resp")
        assert_test "Nombre duplicado rechazado" "$([ "$status" = "400" ] || [ "$status" = "409" ] && echo true || echo false)" "HTTP $status"
    fi
}

# ---------- 6. PRODUCTO IBUA ----------

test_product_ibua() {
    echo ""
    echo "=== 6. PRODUCTO IBUA ==="

    local ts
    ts=$(date +%H%M%S)

    if [ -z "$CATEGORY_ID" ] || [ "$CATEGORY_ID" = "null" ] || [ -z "$UNIT_ID" ] || [ "$UNIT_ID" = "null" ]; then
        fail "Crear producto IBUA" "Falta categoryId o unitId del setup"
        return
    fi

    local taxes="[]"
    if [ -n "$IVA_TYPE_ID" ] && [ "$IVA_TYPE_ID" != "null" ] && [ -n "$IBUA_TYPE_ID" ] && [ "$IBUA_TYPE_ID" != "null" ]; then
        taxes=$(jq -n --arg iva "$IVA_TYPE_ID" --arg ibua "$IBUA_TYPE_ID" \
            '[{taxTypeId:$iva, percentage:19}, {taxTypeId:$ibua, percentage:0}]')
    elif [ -n "$IVA_TYPE_ID" ] && [ "$IVA_TYPE_ID" != "null" ]; then
        taxes=$(jq -n --arg iva "$IVA_TYPE_ID" '[{taxTypeId:$iva, percentage:19}]')
    fi

    local body
    body=$(jq -n --arg sku "BEBIDA-$ts" --arg name "Gaseosa E2E $ts" \
        --arg catId "$CATEGORY_ID" --arg unitId "$UNIT_ID" \
        --argjson taxes "$taxes" \
        '{sku:$sku, name:$name, description:"Gaseosa 350ml test IBUA",
          price:2500, cost:1200, minStock:5,
          categoryId:$catId, unitId:$unitId,
          volumeInMl:350, sugarGramsPerHundredMl:10.5,
          taxes:$taxes, initialStock:50}')

    local resp
    resp=$(api POST "/api/inventory/products" "$body")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    PRODUCT_ID=$(jq_val "$rbody" '.data')

    assert_test "Crear producto IBUA" \
        "$([ "$status" = "201" ] || [ "$status" = "200" ] && [ -n "$PRODUCT_ID" ] && [ "$PRODUCT_ID" != "null" ] && echo true || echo false)" \
        "id=$PRODUCT_ID"

    # Verificar campos IBUA
    if [ -n "$PRODUCT_ID" ] && [ "$PRODUCT_ID" != "null" ]; then
        resp=$(api GET "/api/inventory/products/$PRODUCT_ID")
        rbody=$(api_body "$resp")
        local vol sugar
        vol=$(jq_val "$rbody" '.data.volumeInMl')
        sugar=$(jq_val "$rbody" '.data.sugarGramsPerHundredMl')
        assert_test "volumeInMl en GET" "$([ "$vol" = "350" ] || [ "$vol" = "350.00" ] && echo true || echo false)" "volumeInMl=$vol"
        assert_test "sugarGramsPerHundredMl en GET" "$([ "$sugar" = "10.5" ] || [ "$sugar" = "10.50" ] && echo true || echo false)" "sugar=$sugar"
    fi
}

# ---------- 7. SESION DE CAJA ----------

test_cash_session() {
    echo ""
    echo "=== 7. SESION DE CAJA ==="

    if [ -z "$CASH_REGISTER_ID" ] || [ "$CASH_REGISTER_ID" = "null" ]; then
        fail "Abrir sesion de caja" "No se obtuvo caja por defecto"
        return
    fi

    # Verificar si ya hay una sesion abierta (GET balance la devuelve)
    local balResp
    balResp=$(api GET "/api/cash-register/balance")
    local balBody
    balBody=$(api_body "$balResp")
    local existingSession
    existingSession=$(jq_val "$balBody" '.data.sessionId // empty')

    if [ -n "$existingSession" ] && [ "$existingSession" != "null" ]; then
        SESSION_ID="$existingSession"
        pass "Sesion de caja existente reutilizada" "sessionId=$SESSION_ID"
        return
    fi

    local body
    body=$(jq -n --arg id "$CASH_REGISTER_ID" --arg uid "$USER_ID" '{cashRegisterId:$id, cashierId:$uid, initialAmount:100000}')
    local resp
    resp=$(api POST "/api/cash-register/sessions/open" "$body")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    SESSION_ID=$(jq_val "$rbody" '.data.sessionId')

    if [ -z "$SESSION_ID" ] || [ "$SESSION_ID" = "null" ]; then
        # Tal vez la respuesta tiene otro formato, intentar .data directamente
        SESSION_ID=$(jq_val "$rbody" '.data')
        # O el error dice que ya hay sesion abierta - buscar en sessions
        if [ -z "$SESSION_ID" ] || [ "$SESSION_ID" = "null" ]; then
            local sessResp
            sessResp=$(api GET "/api/cash-register/sessions?status=Open")
            local sessBody
            sessBody=$(api_body "$sessResp")
            SESSION_ID=$(jq_val "$sessBody" '.data[0].id // .data.items[0].id // empty')
        fi
    fi

    assert_test "Abrir sesion de caja" \
        "$([ -n "$SESSION_ID" ] && [ "$SESSION_ID" != "null" ] && echo true || echo false)" \
        "sessionId=$SESSION_ID"
}

# ---------- 8. VENTA CON IBUA ----------

test_sale_with_ibua() {
    echo ""
    echo "=== 8. VENTA CON IBUA ==="

    if [ -z "$PRODUCT_ID" ] || [ "$PRODUCT_ID" = "null" ] || [ -z "$CASH_REGISTER_ID" ] || [ "$CASH_REGISTER_ID" = "null" ]; then
        fail "Venta con IBUA" "Falta productId o cashRegisterId"
        return
    fi

    local body
    body=$(jq -n --arg pid "$PRODUCT_ID" --arg crid "$CASH_REGISTER_ID" \
        '{items:[{productId:$pid, quantity:3}],
          payments:[{method:0, amount:50000, amountTendered:50000}],
          cashRegisterId:$crid,
          customerName:"Consumidor E2E",
          customerPhone:"3001112233",
          customerDocumentType:"Cc",
          customerDocumentNumber:"1234567890",
          notes:"Venta E2E con IBUA"}')

    local resp
    resp=$(api POST "/api/sales" "$body")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    SALE_ID=$(jq_val "$rbody" '.data.saleId')
    SALE_NUMBER=$(jq_val "$rbody" '.data.saleNumber')
    local total
    total=$(jq_val "$rbody" '.data.total')

    assert_test "Venta procesada" \
        "$([ -n "$SALE_ID" ] && [ "$SALE_ID" != "null" ] && echo true || echo false)" \
        "saleNumber=$SALE_NUMBER, total=$total"

    # Total debe ser > 7500 (base) por los impuestos
    local gtBase
    gtBase=$(echo "$total > 7500" | bc -l 2>/dev/null || echo "0")
    assert_test "Total incluye impuestos" "$([ "$gtBase" = "1" ] && echo true || echo false)" "total=$total (>7500 base)"

    # Tax summary
    if [ -n "$SALE_ID" ] && [ "$SALE_ID" != "null" ]; then
        resp=$(api GET "/api/sales/$SALE_ID/tax-summary")
        rbody=$(api_body "$resp")
        local ibuaAmount
        ibuaAmount=$(jq_val "$rbody" '[.data[] | select(.taxTypeName | test("ibua";"i"))][0].amount // empty')
        assert_test "IBUA en tax-summary" \
            "$([ -n "$ibuaAmount" ] && echo true || echo false)" \
            "ibuaAmount=$ibuaAmount"
    fi
}

# ---------- 9. STOCK BAJO ----------

test_low_stock() {
    echo ""
    echo "=== 9. REPORTE STOCK BAJO ==="

    local resp
    resp=$(api GET "/api/reports/low-stock-products")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    local success
    success=$(jq_val "$rbody" '.success')
    assert_test "GET low-stock-products" "$([ "$success" = "true" ] && echo true || echo false)" "HTTP $status"
}

# ---------- 10. PDF RECIBO ----------

test_receipt() {
    echo ""
    echo "=== 10. PDF RECIBO ==="

    if [ -z "$SALE_ID" ] || [ "$SALE_ID" = "null" ]; then
        fail "Obtener PDF" "No hay venta"
        return
    fi

    local outFile="/tmp/e2e-receipt-${SALE_NUMBER}.pdf"
    local httpCode
    httpCode=$(curl -s -o "$outFile" -w "%{http_code}" \
        -H "X-Tenant-Slug: $TENANT_SLUG" \
        -H "Authorization: Bearer $TOKEN" \
        "${BASE_URL}/api/sales/${SALE_ID}/receipt")

    local fileSize=0
    [ -f "$outFile" ] && fileSize=$(stat -c%s "$outFile" 2>/dev/null || stat -f%z "$outFile" 2>/dev/null || echo 0)

    assert_test "PDF recibo descargado" \
        "$([ "$httpCode" = "200" ] && [ "$fileSize" -gt 500 ] 2>/dev/null && echo true || echo false)" \
        "HTTP $httpCode, size=${fileSize}B -> $outFile"
}

# ---------- 11. RESUMEN DE CAJA (traduccion) ----------

test_cash_summary() {
    echo ""
    echo "=== 11. RESUMEN DE CAJA (traduccion) ==="

    if [ -z "$SESSION_ID" ] || [ "$SESSION_ID" = "null" ]; then
        fail "Resumen de caja" "No hay sesion abierta"
        return
    fi

    local resp
    resp=$(api GET "/api/cash-register/sessions/$SESSION_ID/summary")
    local rbody
    rbody=$(api_body "$resp")
    local success
    success=$(jq_val "$rbody" '.success')
    assert_test "Resumen de caja OK" "$([ "$success" = "true" ] && echo true || echo false)"

    local types
    types=$(jq_val "$rbody" '[.data.movements[].type] | unique | join(", ")')
    local hasSpanish
    hasSpanish=$(echo "$types" | grep -qiE "venta en efectivo|monto de apertura" && echo true || echo false)
    assert_test "Movimientos traducidos al espanol" "$hasSpanish" "types=$types"
}

# ---------- 12. HISTORIAL ----------

test_sales_history() {
    echo ""
    echo "=== 12. HISTORIAL DE VENTAS ==="

    local resp
    resp=$(api GET "/api/sales?page=1&pageSize=5")
    local rbody
    rbody=$(api_body "$resp")
    local found
    found=$(jq_val "$rbody" --arg sn "$SALE_NUMBER" '[.data.items[] | select(.saleNumber==$sn)] | length')
    assert_test "Venta en historial" "$([ "$found" -ge 1 ] 2>/dev/null && echo true || echo false)" "saleNumber=$SALE_NUMBER"
}

# ---------- 13. DEVOLUCION ----------

test_return() {
    echo ""
    echo "=== 13. DEVOLUCION ==="

    if [ -z "$SALE_ID" ] || [ "$SALE_ID" = "null" ]; then
        fail "Devolucion" "No hay venta"
        return
    fi

    local resp
    resp=$(api POST "/api/sales/$SALE_ID/return" '{"reason":"Test E2E - devolucion automatizada"}')
    local status
    status=$(api_status "$resp")
    assert_test "Devolucion procesada" "$([ "$status" = "200" ] && echo true || echo false)" "HTTP $status"

    # Verificar stock restaurado (50)
    if [ -n "$PRODUCT_ID" ] && [ "$PRODUCT_ID" != "null" ]; then
        resp=$(api GET "/api/inventory/products/$PRODUCT_ID")
        local rbody
        rbody=$(api_body "$resp")
        local stock
        stock=$(jq_val "$rbody" '.data.stock')
        assert_test "Stock restaurado tras devolucion" "$([ "$stock" = "50" ] && echo true || echo false)" "stock=$stock (esperado=50)"
    fi
}

# ---------- 14. CERRAR SESION ----------

test_close_session() {
    echo ""
    echo "=== 14. CERRAR SESION DE CAJA ==="

    if [ -z "$SESSION_ID" ] || [ "$SESSION_ID" = "null" ]; then
        fail "Cerrar sesion" "No hay sesion"
        return
    fi

    local resp
    resp=$(api POST "/api/cash-register/sessions/$SESSION_ID/close" '{"countedAmount":0,"notes":"Cierre E2E automatizado","forceClose":true}')
    local status
    status=$(api_status "$resp")
    assert_test "Sesion de caja cerrada" "$([ "$status" = "200" ] && echo true || echo false)" "HTTP $status"
}

# ---------- 15. CAJAS REGISTRADORAS CRUD ----------

test_cash_register_crud() {
    echo ""
    echo "=== 15. CAJAS REGISTRADORAS CRUD ==="

    local ts
    ts=$(date +%H%M%S)

    local body
    body=$(jq -n --arg n "Caja E2E $ts" '{name:$n, description:"Caja de prueba automatizada"}')
    local resp
    resp=$(api POST "/api/cash-register" "$body")
    local status
    status=$(api_status "$resp")
    local rbody
    rbody=$(api_body "$resp")
    local newRegId
    newRegId=$(jq_val "$rbody" '.data')

    assert_test "Crear caja registradora" \
        "$([ "$status" = "201" ] || [ "$status" = "200" ] && [ -n "$newRegId" ] && [ "$newRegId" != "null" ] && echo true || echo false)" \
        "id=$newRegId"

    if [ -n "$newRegId" ] && [ "$newRegId" != "null" ]; then
        # Editar
        body=$(jq -n --arg n "Caja E2E Upd $ts" '{name:$n, description:"Caja editada"}')
        resp=$(api PUT "/api/cash-register/$newRegId" "$body")
        status=$(api_status "$resp")
        assert_test "Editar caja registradora" "$([ "$status" = "200" ] && echo true || echo false)"

        # Toggle (desactivar)
        resp=$(api PATCH "/api/cash-register/$newRegId/toggle" '{"active":false}')
        status=$(api_status "$resp")
        rbody=$(api_body "$resp")
        assert_test "Toggle caja (desactivar)" "$([ "$status" = "200" ] && echo true || echo false)" "HTTP $status $(echo "$rbody" | head -c 100)"
    fi
}

# ---------- 16. REPORTES ----------

test_reports() {
    echo ""
    echo "=== 16. REPORTES ==="

    local today
    today=$(date +%Y-%m-%d)

    local resp rbody success status

    resp=$(api GET "/api/reports/sales-summary?from=$today&to=$today")
    status=$(api_status "$resp")
    rbody=$(api_body "$resp")
    success=$(jq_val "$rbody" '.success')
    assert_test "Resumen de ventas" "$([ "$success" = "true" ] && echo true || echo false)" "HTTP $status"

    resp=$(api GET "/api/reports/cash-flow?from=$today&to=$today")
    status=$(api_status "$resp")
    rbody=$(api_body "$resp")
    success=$(jq_val "$rbody" '.success')
    assert_test "Flujo de caja" "$([ "$success" = "true" ] && echo true || echo false)" "HTTP $status"

    resp=$(api GET "/api/reports/inventory-summary")
    status=$(api_status "$resp")
    rbody=$(api_body "$resp")
    success=$(jq_val "$rbody" '.success')
    assert_test "Resumen de inventario" "$([ "$success" = "true" ] && echo true || echo false)" "HTTP $status"
}

# ---------- RESUMEN ----------

show_summary() {
    echo ""
    echo "=================================================="
    echo "  RESULTADO E2E STAGING"
    echo "=================================================="
    echo "  Passed:  $PASSED"
    echo "  Failed:  $FAILED"
    echo "  Total:   $((PASSED + FAILED))"
    echo "=================================================="

    if [ "$FAILED" -gt 0 ]; then
        echo ""
        echo "  Fallos:"
        echo -e "$FAIL_LIST"
    fi
    echo ""
}

# ---------- MAIN ----------

echo "=== E2E STAGING - AXON POS ==="
echo "URL:    $BASE_URL"
echo "Tenant: $TENANT_SLUG"
echo "Email:  $EMAIL"
echo "Fecha:  $(date '+%Y-%m-%d %H:%M:%S')"

test_login || { show_summary; exit 1; }
test_setup
test_suppliers
test_customers
test_units_crud
test_product_ibua
test_cash_session
test_sale_with_ibua
test_low_stock
test_receipt
test_cash_summary
test_sales_history
test_return
test_close_session
test_cash_register_crud
test_reports

show_summary

[ "$FAILED" -gt 0 ] && exit 1
exit 0
