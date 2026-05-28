#!/bin/bash
# Wait for SQL Server to start
echo "Waiting for SQL Server to boot..."

# Detect sqlcmd path (handles tools18 in SQL Server 2022 vs tools in SQL Server 2019)
SQLCMD_PATH=""
if [ -f /opt/mssql-tools18/bin/sqlcmd ]; then
    SQLCMD_PATH="/opt/mssql-tools18/bin/sqlcmd"
    echo "Detected sqlcmd at $SQLCMD_PATH (Tools v18)"
elif [ -f /opt/mssql-tools/bin/sqlcmd ]; then
    SQLCMD_PATH="/opt/mssql-tools/bin/sqlcmd"
    echo "Detected sqlcmd at $SQLCMD_PATH (Tools v17)"
else
    SQLCMD_PATH="sqlcmd"
    echo "Falling back to system PATH for sqlcmd"
fi

for i in {1..100}; do
    # Using 127.0.0.1 instead of localhost avoids IPv6 resolution delays
    # Passing -C trusts the self-signed SSL certificate inside the container
    $SQLCMD_PATH -S 127.0.0.1 -U sa -P "Your_Password123!" -Q "SELECT 1" -C &>/dev/null
    if [ $? -eq 0 ]; then
        echo "SQL Server is up! Executing init-db.sql..."
        $SQLCMD_PATH -S 127.0.0.1 -U sa -P "Your_Password123!" -d master -i /usr/config/init-db.sql -C
        echo "Databases initialized successfully."
        # Create health check file
        touch /tmp/sqlserver-ready
        break
    fi
    echo "SQL Server is still starting... ($i/100)"
    sleep 2
done
