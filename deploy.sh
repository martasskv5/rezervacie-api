#!/bin/bash

# Configuration
APP_NAME="rezervacie-api"
PUBLISH_DIR="./bin/Debug/net10.0/publish" # Update to your .NET version
TARGET_DIR="/var/www/$APP_NAME"
SERVICE_FILE="$APP_NAME.service"

echo "🚀 Starting deployment for $APP_NAME..."

# 1. Build and Publish
echo "🔨 Building project..."
dotnet publish -c Debug

# 2. Ensure target directory exists and has correct permissions
echo "📁 Preparing target directory..."
sudo mkdir -p $TARGET_DIR
sudo chown $USER:$USER $TARGET_DIR

# 3. Stop service before replacing files
echo "🛑 Stopping service..."
sudo systemctl stop $SERVICE_FILE || true

# 4. Copy published files
echo "🚚 Deploying files to $TARGET_DIR..."
cp -r $PUBLISH_DIR/* $TARGET_DIR/

# 5. Update systemd service definition (if changed)
echo "⚙️  Updating systemd service..."
sudo cp ./$SERVICE_FILE /etc/systemd/system/
sudo systemctl daemon-reload

# 6. Restart and Enable
echo "🔄 Restarting service..."
sudo systemctl enable $SERVICE_FILE
sudo systemctl start $SERVICE_FILE

echo "✅ Deployment complete! App should be running on http://localhost:5000"
sudo systemctl status $SERVICE_FILE --no-pager
