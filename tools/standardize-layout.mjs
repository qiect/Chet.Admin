#!/usr/bin/env node
/**
 * 将后端从仓库根目录迁移到 apps/admin-api，并同步根目录文档和工具引用。
 * 仅处理目录边界，.NET 项目名称和命名空间保持 Chet.Admin.*。
 *
 * 用法
 *   node tools/standardize-layout.mjs
 *   node tools/standardize-layout.mjs --dry-run
 */
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { promises as fs } from 'node:fs';

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const rootDir = path.resolve(scriptDir, '..');
const dryRun = process.argv.includes('--dry-run');
const oldBackendDir = path.join(rootDir, 'backend');
const newBackendDir = path.join(rootDir, 'apps', 'admin-api');
const textExtensions = new Set(['.md', '.mjs', '.js', '.json', '.yml', '.yaml', '.xml', '.config', '.gitignore']);

async function exists(target) {
  try { await fs.access(target); return true; } catch { return false; }
}

async function walk(dir, files = []) {
  for (const entry of await fs.readdir(dir, { withFileTypes: true })) {
    if (['node_modules', 'bin', 'obj', '.git', '.vs', '.turbo', 'dist'].includes(entry.name)) continue;
    const fullPath = path.join(dir, entry.name);
    if (entry.isDirectory()) await walk(fullPath, files);
    else if (textExtensions.has(path.extname(entry.name).toLowerCase()) || entry.name === '.gitignore') files.push(fullPath);
  }
  return files;
}

function replaceRootReference(content) {
  return content
    .replaceAll('Chet.Admin.Api/', 'apps/admin-api/')
    .replaceAll('Chet.Admin.Api\\', 'apps\\admin-api\\')
    .replaceAll('Chet.Admin.slnx', 'Chet.Admin.Backend.slnx')
    .replaceAll('cd Chet.Admin.Api', 'cd apps/admin-api')
    .replace(/(?<!apps\/)backend\//g, 'apps/admin-api/')
    .replace(/(?<!apps\\)backend\\/g, 'apps\\admin-api\\')
    .replaceAll('working-directory: backend', 'working-directory: apps/admin-api');
}

async function main() {
  const oldExists = await exists(oldBackendDir);
  const newExists = await exists(newBackendDir);
  if (!oldExists && newExists) {
    console.log('apps/admin-api 已完成布局迁移，无需重复执行。');
    return;
  }
  if (oldExists && newExists) throw new Error('backend 和 apps/admin-api 同时存在，为避免覆盖，本次操作已停止。');
  if (!oldExists && !newExists) throw new Error('未找到 backend 目录。');

  const files = await walk(rootDir);
  let changed = 0;
  for (const file of files) {
    if (file.startsWith(oldBackendDir) || file.startsWith(newBackendDir) || file === path.join(rootDir, 'tools', 'standardize-layout.mjs')) continue;
    const content = await fs.readFile(file, 'utf8');
    const updated = replaceRootReference(content);
    if (updated !== content) {
      changed++;
      if (!dryRun) await fs.writeFile(file, updated, 'utf8');
    }
  }

  if (dryRun) {
    console.log(`[DRY RUN] 将更新 ${changed} 个根目录文件，并将 backend 移动到 apps/admin-api。`);
    return;
  }

  await fs.mkdir(path.dirname(newBackendDir), { recursive: true });
  await fs.rename(oldBackendDir, newBackendDir);
  console.log(`已更新 ${changed} 个根目录文件，并将 backend 移动到 apps/admin-api。`);
}

main().catch((error) => {
  console.error(error.message);
  process.exitCode = 1;
});
