/**
 * 编译校验：替换完成后跑 dotnet build 确认无断裂
 */
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import path from 'node:path';
import { promises as fs } from 'node:fs';

const execFileAsync = promisify(execFile);

async function listSlnx(dir) {
  try {
    const entries = await fs.readdir(dir, { withFileTypes: true });
    return entries
      .filter((e) => e.isFile() && e.name.endsWith('.slnx'))
      .map((e) => path.join(dir, e.name))
      .sort();
  } catch {
    return [];
  }
}

/**
 * 查找后端 slnx 文件（只返回真实存在的路径）
 * @param {string} rootDir  项目根目录
 * @returns {Promise<string|null>}
 */
export async function findSlnx(rootDir) {
  // 优先 apps/admin-api，兼容旧 apps/backend 与根目录布局
  for (const dir of [path.join(rootDir, 'apps', 'admin-api'), path.join(rootDir, 'apps', 'backend'), rootDir]) {
    const found = await listSlnx(dir);
    if (found.length > 0) return found[0];
  }

  // 兜底：递归查找第一个 .slnx
  return findFirst(rootDir, '.slnx');
}

async function findFirst(dir, ext, depth = 0) {
  if (depth > 3) return null;
  let entries;
  try {
    entries = await fs.readdir(dir, { withFileTypes: true });
  } catch {
    return null;
  }
  for (const e of entries) {
    if (e.isFile() && e.name.endsWith(ext)) {
      return path.join(dir, e.name);
    }
  }
  for (const e of entries) {
    if (e.isDirectory() && !['node_modules', 'bin', 'obj', '.git', 'dist'].includes(e.name)) {
      const found = await findFirst(path.join(dir, e.name), ext, depth + 1);
      if (found) return found;
    }
  }
  return null;
}

/**
 * 运行 dotnet build 校验（以退出码判断成败，避免依赖本地化输出文案）
 * @param {string} slnxPath
 * @returns {Promise<{success: boolean, output: string, unavailable?: boolean}>}
 */
export async function validateDotnetBuild(slnxPath) {
  try {
    const { stdout, stderr } = await execFileAsync(
      'dotnet',
      ['build', slnxPath, '-c', 'Debug', '--nologo', '-v', 'minimal'],
      { maxBuffer: 10 * 1024 * 1024, cwd: path.dirname(slnxPath), windowsHide: true },
    );
    return { success: true, output: `${stdout}${stderr}`.trim() };
  } catch (e) {
    if (e.code === 'ENOENT') {
      return { success: false, unavailable: true, output: '未找到 dotnet 命令，请确认已安装 .NET SDK 并加入 PATH' };
    }
    const output = [e.stdout, e.stderr, e.message]
      .filter(Boolean)
      .map((part) => String(part))
      .join('\n')
      .trim();
    return { success: false, output };
  }
}
