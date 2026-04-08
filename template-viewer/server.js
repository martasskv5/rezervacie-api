const express = require('express');
const path = require('path');
const fs = require('fs');
const cors = require('cors');

const app = express();
const PORT = 3001;

app.use(cors());
app.use(express.static(__dirname));

// API endpoint to get all templates
app.get('/api/templates', (req, res) => {
  const templateDir = path.join(__dirname, '..', 'EmailTemplates');
  
  try {
    const files = fs.readdirSync(templateDir);
    const htmlFiles = files.filter(file => file.endsWith('.html'));
    
    const templates = htmlFiles.map(file => ({
      name: file,
      displayName: file.replace(/([A-Z])/g, ' $1').replace('.html', '').trim()
    }));
    
    res.json(templates);
  } catch (error) {
    res.status(500).json({ error: 'Failed to read templates directory' });
  }
});

// API endpoint to get a specific template
app.get('/api/templates/:name', (req, res) => {
  const templatePath = path.join(__dirname, '..', 'EmailTemplates', req.params.name);
  
  // Security check: ensure path is within EmailTemplates
  const normalizedPath = path.normalize(templatePath);
  const templateDir = path.normalize(path.join(__dirname, '..', 'EmailTemplates'));
  
  if (!normalizedPath.startsWith(templateDir)) {
    return res.status(403).json({ error: 'Access denied' });
  }
  
  try {
    const content = fs.readFileSync(templatePath, 'utf-8');
    res.json({ name: req.params.name, content });
  } catch (error) {
    res.status(404).json({ error: 'Template not found' });
  }
});

app.listen(PORT, () => {
  console.log(`\n📧 Email Template Viewer running at http://localhost:${PORT}\n`);
});
