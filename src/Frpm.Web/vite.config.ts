import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import path from 'node:path';
import fs from 'node:fs';
import { execSync } from 'node:child_process';

function readAppVersion(): string {
  if (process.env.APP_VERSION) return process.env.APP_VERSION;
  try {
    const propsPath = path.resolve(import.meta.dirname, '../../Directory.Build.props');
    if (fs.existsSync(propsPath)) {
      const xml = fs.readFileSync(propsPath, 'utf-8');
      const match = xml.match(/<Version>([^<]+)<\/Version>/);
      if (match?.[1]) return match[1].trim();
    }
  } catch {
    // ignore
  }
  return '1.0.2';
}

function readGitCommit(): string {
  if (process.env.GIT_COMMIT && process.env.GIT_COMMIT.trim()) {
    return process.env.GIT_COMMIT.trim().slice(0, 7);
  }
  try {
    return execSync('git rev-parse --short HEAD', { stdio: ['ignore', 'pipe', 'ignore'] })
      .toString()
      .trim();
  } catch {
    return 'local';
  }
}

export default defineConfig({
  plugins: [react(), tailwindcss()],
  define: {
    __APP_VERSION__: JSON.stringify(readAppVersion()),
    __GIT_COMMIT__: JSON.stringify(readGitCommit()),
  },
  resolve: {
    alias: {
      '@': path.resolve(import.meta.dirname, './src'),
    },
  },
  build: {
    outDir: path.resolve(import.meta.dirname, '../Frpm/wwwroot'),
    emptyOutDir: true,
    sourcemap: false,
  },
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5220',
        changeOrigin: true,
      },
      '/oauth': {
        target: 'http://localhost:5220',
        changeOrigin: true,
      },
      '/health': {
        target: 'http://localhost:5220',
        changeOrigin: true,
      },
    },
  },
});
