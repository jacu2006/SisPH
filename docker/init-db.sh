#!/usr/bin/env bash
set -euo pipefail

SQLCMD="/opt/mssql-tools18/bin/sqlcmd"
DB_HOST="sisph-db,1433"

if [ -z "${MSSQL_SA_PASSWORD:-}" ]; then
    echo "[sisph-db-init] ERROR: La variable MSSQL_SA_PASSWORD no está definida." >&2
    exit 1
fi

echo "[sisph-db-init] Verificando estado de la base de datos SisPH en ${DB_HOST}..."

TABLE_ID=$("$SQLCMD" -S "$DB_HOST" -U sa -P "$MSSQL_SA_PASSWORD" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT ISNULL(CAST(OBJECT_ID(N'SisPH.dbo.Usuario', N'U') AS NVARCHAR(30)), N'');" | tr -d '[:space:]')

if [ -n "$TABLE_ID" ]; then
    echo "[sisph-db-init] La base de datos SisPH y la tabla dbo.Usuario ya existen (OBJECT_ID=${TABLE_ID}). No se requieren cambios."
    exit 0
fi

echo "[sisph-db-init] Base de datos no inicializada. Ejecutando /scripts/SisPH.sql..."
"$SQLCMD" -S "$DB_HOST" -U sa -P "$MSSQL_SA_PASSWORD" -C -I -b -i /scripts/SisPH.sql

echo "[sisph-db-init] Inicialización de la base de datos SisPH completada exitosamente."
exit 0
