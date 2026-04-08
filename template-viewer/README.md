# Email Template Viewer

A dynamic email template showcase and preview tool that automatically loads all templates from the `EmailTemplates` folder.

## Features

✨ **Dynamic Template Loading** - Automatically discovers and loads all `.html` templates from the EmailTemplates folder

📱 **Responsive Preview** - Switch between Desktop, Mobile, and Tablet preview modes

🎨 **Live Preview** - See your templates rendered in real-time with proper styling

📋 **Copy & Download** - Easily copy HTML to clipboard or download individual templates

🔍 **Source Code View** - Toggle between visual preview and source code view

## Setup

### 1. Install Dependencies

From the `template-viewer` directory:

```bash
npm install
# or with pnpm
pnpm install
```

### 2. Start the Server

```bash
npm start
# or with pnpm
pnpm start
```

You should see:
```
📧 Email Template Viewer running at http://localhost:3001
```

### 3. Open in Browser

Navigate to: **http://localhost:3001**

## How to Use

1. **Browse Templates** - Click any template in the left sidebar to preview it
2. **Change View Mode** - Use the device buttons (🖥️ 📱 📱) to preview different screen sizes
3. **View Source Code** - Check the "View Source" checkbox to see the HTML
4. **Copy Template** - Click "📋 Copy HTML" to copy the template to your clipboard
5. **Download Template** - Click "⬇️ Download" to download the template file

## Project Structure

```
template-viewer/
├── server.js          # Express server that serves templates
├── index.html         # Template viewer UI
├── package.json       # Dependencies
└── README.md          # This file

../EmailTemplates/
├── ConfirmationEmail.html
├── ResetPasswordEmail.html
└── ... (other templates)
```

## API Endpoints

The viewer uses two endpoints from the server:

- `GET /api/templates` - Returns list of all available templates
- `GET /api/templates/:name` - Returns the HTML content of a specific template

## Features in Detail

### Template List
- Automatically formatted display names (CamelCase → Title Case)
- Active state highlighting
- Responsive sidebar (becomes a grid on mobile)

### Preview Modes
- **Desktop** (100%) - Full width preview
- **Mobile** (480px) - Mobile phone simulation
- **Tablet** (768px) - Tablet simulation

### Source Code View
- Full syntax-highlighted HTML view
- Perfect for copying individual templates
- Dark theme for comfortable reading

### Copy & Download
- **Copy** uses browser clipboard API
- **Download** starts an automatic file download
- Feedback toast on successful copy

## Security

- Path traversal prevention: Only files in the EmailTemplates folder can be accessed
- CORS enabled for local development
- No external dependencies for the viewer UI

## Troubleshooting

### "Failed to load templates"
- Ensure the server is running: `npm start`
- Check that port 3001 is available
- Verify EmailTemplates folder exists at `../EmailTemplates`

### Templates not showing
- Ensure template files have `.html` extension
- Check that templates are in the `../EmailTemplates` directory
- Restart the server after adding new templates

### Preview not displaying
- Open browser console (F12) to check for errors
- Ensure templates have valid HTML structure
- Check that templates don't have external resource dependencies

## Development

To modify the viewer:

1. Edit `index.html` for UI/styling changes
2. Edit `server.js` for API endpoint modifications
3. Restart server after changes to `server.js`
4. Browser should auto-reload changes to `index.html`

## Adding New Templates

Simply add new `.html` files to the `EmailTemplates` folder and refresh the page. The viewer will automatically discover and display them in the template list.

Example:
```
EmailTemplates/
├── ConfirmationEmail.html
├── ResetPasswordEmail.html
├── WelcomeEmail.html          ← New template
└── ... more templates
```

## License

Part of the Rezervacie API project
