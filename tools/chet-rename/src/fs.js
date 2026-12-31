/**
 * 文件系统操作：扫描、内容替换、文件/文件夹重命名
 *
 * 执行顺序（避免路径失效）：
 *   1. 扫描所有待处理文件
 *   2. 分析并写入文件内容替换（此时路径还没变，引用不会断）
 *   3. 重命名文件（.csproj / .slnx / .db 等）
 *   4. 重命名文件夹（从最深的叶子目录向根目录逐层改）
 */
import { promises as fs } from 'node:fs';
import path from 'node:path';

// ─── 跳过规则 ────────────────────────────────────────────────

/** 跳过的目录名（构建产物 / 版本控制 / 依赖 / 工具自身） */
const SKIP_DIRS = new Set([
  'node_modules', 'bin', 'obj', '.git', '.vs', 'dist',
  '.turbo', '.cache', 'coverage', 'tools', 'logs',
]);

/** 待处理的文件扩展名白名单 */
const INCLUDE_EXTENSIONS = new Set([
  '.cs', '.csproj', '.slnx', '.sln', '.json', '.env',
  '.vue', '.ts', '.tsx', '.js', '.mjs', '.md', '.yml', '.yaml',
  '.html', '.config', '.xml', '.sh', '.svg', '.snap', '.dockerfile',
]);

/** 无扩展名但需要处理的特殊文件名 */
const INCLUDE_FILENAMES = new Set([
  'Dockerfile', 'dockerfile', '.env', '.env.development', '.env.production',
  '.env.analyze', '.gitignore', '.dockerignore',
]);

/** 不处理的锁文件（体积大且不应被改写） */
const SKIP_FILENAMES = new Set([
  'pnpm-lock.yaml', 'package-lock.json', 'yarn.lock', 'npm-shrinkwrap.json',
]);

/**
 * 判断文件是否应该被处理
 */
function shouldInclude(filePath) {
  const basename = path.basename(filePath);
  if (SKIP_FILENAMES.has(basename)) return false;
  if (INCLUDE_FILENAMES.has(basename)) return true;
  const ext = path.extname(filePath).toLowerCase();
  return INCLUDE_EXTENSIONS.has(ext);
}

/**
 * 判断目录是否应该被跳过
 */
function shouldSkipDir(dirName) {
  return SKIP_DIRS.has(dirName);
}

// ─── 文件扫描 ────────────────────────────────────────────────

/**
 * 递归扫描目录，返回所有待处理的文件路径
 * @param {string} rootDir  扫描根目录
 * @returns {Promise<string[]>}  绝对路径列表
 */
export async function scanFiles(rootDir) {
  const results = [];

  async function walk(dir) {
    let entries;
    try {
      entries = await fs.readdir(dir, { withFileTypes: true });
    } catch {
      return; // 无权限或不存在
    }

    for (const entry of entries) {
      const fullPath = path.join(dir, entry.name);
      if (entry.isDirectory()) {
        if (!shouldSkipDir(entry.name)) {
          await walk(fullPath);
        }
      } else if (entry.isFile() && shouldInclude(fullPath)) {
        results.push(fullPath);
      }
    }
  }

  await walk(rootDir);
  return results;
}

// ─── 内容替换 ────────────────────────────────────────────────

function escapeRegExp(text) {
  return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

/**
 * 把替换表编译为单遍正则，长 token 优先匹配。
 * 单遍替换的意义：新名称里即使包含旧 token 的片段，也不会被二次替换。
 * @param {Array<[string,string]>} replacements
 * @returns {{regex: RegExp, map: Map<string,string>} | null}
 */
export function compileReplacements(replacements) {
  const effective = (replacements ?? [])
    .filter(([oldToken, newToken]) => oldToken && oldToken !== newToken)
    .sort((a, b) => b[0].length - a[0].length);
  if (effective.length === 0) return null;

  const map = new Map();
  for (const [oldToken, newToken] of effective) {
    if (!map.has(oldToken)) map.set(oldToken, newToken);
  }
  const pattern = [...map.keys()].map(escapeRegExp).join('|');
  return { regex: new RegExp(pattern, 'g'), map };
}

/**
 * 对单个文件内容执行所有替换（单遍，无级联）
 * @param {string} content   原始内容
 * @param {Array<[string,string]> | {regex: RegExp, map: Map<string,string>} | null} replacements
 * @returns {{content: string, changed: boolean, matchCount: number}}
 */
export function replaceContent(content, replacements) {
  const compiled = Array.isArray(replacements) || replacements === null
    ? compileReplacements(replacements)
    : replacements;
  if (!compiled || !content) {
    return { content, changed: false, matchCount: 0 };
  }

  let matchCount = 0;
  const result = content.replace(compiled.regex, (matched) => {
    matchCount++;
    return compiled.map.get(matched);
  });

  return { content: result, changed: matchCount > 0, matchCount };
}

/**
 * 分析所有文件的内容替换（不写入），返回执行计划
 * @param {string[]} files
 * @param {Array<[string,string]>} replacements
 * @returns {Promise<{changedFiles: number, totalMatches: number, details: Array<{file: string, matchCount: number}>, pending: Array<{file: string, content: string}>}>}
 */
export async function planReplacements(files, replacements) {
  const compiled = compileReplacements(replacements);
  const details = [];
  const pending = [];
  let totalMatches = 0;

  if (!compiled) {
    return { changedFiles: 0, totalMatches: 0, details, pending };
  }

  for (const filePath of files) {
    let content;
    try {
      content = await fs.readFile(filePath, 'utf-8');
    } catch {
      continue; // 二进制文件或无权限，跳过
    }
    if (content.includes('\u0000')) continue; // 二进制内容

    const { content: newContent, changed, matchCount } = replaceContent(content, compiled);
    if (!changed) continue;

    totalMatches += matchCount;
    details.push({ file: filePath, matchCount });
    pending.push({ file: filePath, content: newContent });
  }

  return { changedFiles: pending.length, totalMatches, details, pending };
}

/**
 * 写入已分析好的替换计划
 * @param {{pending: Array<{file: string, content: string}>}} plan
 * @returns {Promise<number>} 写入的文件数
 */
export async function applyReplacementPlan(plan) {
  let written = 0;
  for (const { file, content } of plan.pending) {
    await fs.writeFile(file, content, 'utf-8');
    written++;
  }
  return written;
}

/**
 * 批量替换文件内容（分析 + 可选写入）
 * @param {string[]} files  文件路径列表
 * @param {Array<[string,string]>} replacements  替换映射表
 * @param {boolean} dryRun  只报告不写入
 * @returns {Promise<{changedFiles: number, totalMatches: number, details: Array}>}
 */
export async function replaceAllFiles(files, replacements, dryRun = false) {
  const plan = await planReplacements(files, replacements);
  if (!dryRun) {
    await applyReplacementPlan(plan);
  }
  return {
    changedFiles: plan.changedFiles,
    totalMatches: plan.totalMatches,
    details: plan.details,
  };
}

// ─── 文件 / 文件夹重命名 ─────────────────────────────────────

function applyName(name, compiled) {
  if (!compiled) return name;
  return name.replace(compiled.regex, (matched) => compiled.map.get(matched));
}

/**
 * 对文件名（basename）执行替换，保持目录路径不变
 * 目录路径的变化由 executeDirRenames 处理，避免目录不存在导致 rename 失败
 * @param {string} filePath  原始路径
 * @param {Array<[string,string]> | {regex: RegExp, map: Map<string,string>} | null} replacements
 * @returns {string}  替换文件名后的路径（目录不变）
 */
function replaceFileNameOnly(filePath, replacements) {
  const compiled = Array.isArray(replacements) || replacements === null
    ? compileReplacements(replacements)
    : replacements;
  if (!compiled) return filePath;
  const dir = path.dirname(filePath);
  const oldName = path.basename(filePath);
  const newName = applyName(oldName, compiled);
  return newName === oldName ? filePath : path.join(dir, newName);
}

/**
 * 收集需要重命名的文件（仅文件名含目标 token，如 .csproj / .slnx / .db）
 * 注意：只改文件名，不改目录路径。目录路径由 executeDirRenames 后续处理
 * @param {string[]} files  所有文件路径
 * @param {Array<[string,string]>} replacements
 * @returns {Array<{from: string, to: string}>}
 */
export function collectFileRenames(files, replacements) {
  const compiled = compileReplacements(replacements);
  const renames = [];
  for (const filePath of files) {
    const newPath = replaceFileNameOnly(filePath, compiled);
    if (newPath !== filePath) {
      renames.push({ from: filePath, to: newPath });
    }
  }
  return renames;
}

/**
 * 收集需要重命名的文件夹（目录名含目标 token）
 * @param {string} rootDir  扫描根目录
 * @param {Array<[string,string]>} replacements
 * @returns {Promise<Array<{from: string, to: string}>>}  按深度降序排列（叶子优先）
 */
export async function collectDirRenames(rootDir, replacements) {
  const compiled = compileReplacements(replacements);
  const dirsToRename = [];
  if (!compiled) return dirsToRename;

  async function walk(dir) {
    let entries;
    try {
      entries = await fs.readdir(dir, { withFileTypes: true });
    } catch {
      return;
    }

    for (const entry of entries) {
      if (!entry.isDirectory() || shouldSkipDir(entry.name)) continue;
      const fullPath = path.join(dir, entry.name);
      await walk(fullPath); // 先递归子目录（保证叶子优先收集）

      const newName = applyName(entry.name, compiled);
      if (newName !== entry.name) {
        dirsToRename.push({ from: fullPath, to: path.join(dir, newName) });
      }
    }
  }

  await walk(rootDir);
  // walk 是先递归再收集，所以 dirsToRename 已经是按深度降序（叶子优先）
  return dirsToRename;
}

async function executeRenames(renames, kind) {
  let renamed = 0;
  const failures = [];
  for (const { from, to } of renames) {
    try {
      await fs.rename(from, to);
      renamed++;
    } catch (e) {
      failures.push({ from, to, error: e.message });
      console.error(`  ${kind}重命名失败: ${from} -> ${to}\n  ${e.message}`);
    }
  }
  return { renamed, failures };
}

/**
 * 执行文件重命名
 * @param {Array<{from:string,to:string}>} renames
 * @returns {Promise<{renamed: number, failures: Array<{from:string,to:string,error:string}>}>}
 */
export async function executeFileRenames(renames) {
  return executeRenames(renames, '文件');
}

/**
 * 执行文件夹重命名（叶子优先，避免父目录先改导致子路径失效）
 * @param {Array<{from:string,to:string}>} renames  已按深度降序排列
 * @returns {Promise<{renamed: number, failures: Array<{from:string,to:string,error:string}>}>}
 */
export async function executeDirRenames(renames) {
  return executeRenames(renames, '文件夹');
}
