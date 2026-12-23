#!/bin/bash
set -e

run_sql() {
    /opt/mssql-tools18/bin/sqlcmd -C -S db -U sa -b -r1 "$@"
}

run_sql -Q "IF DB_ID('LastOrders') IS NULL CREATE DATABASE LastOrders"

table_count=$(run_sql -d LastOrders -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.tables WHERE name IN ('Subscriptions', 'Charges')")

if [ "$table_count" = "2" ]; then
    echo "The tables already exist. Nothing was changed."
    exit 0
fi

{
    echo "SET NOCOUNT ON;"
    echo "SET XACT_ABORT ON;"
    echo "BEGIN TRANSACTION;"
    cat /db/schema.sql /db/sample-data.sql
    echo "COMMIT;"
} > /tmp/load.sql

run_sql -d LastOrders -i /tmp/load.sql

echo "Setup complete. LastOrders now has its tables and sample data."
