/**
 * 终端彩色日志（零依赖，ANSI 转义码）
 * 非 TTY 或设置了 NO_COLOR 时自动关闭颜色。
 */
import path from 'node:path';

const useColor = Boolean(process.stdout.isTTY) && !process.env.NO_COLOR;

const RESET = useColor ? '\x1b[0m' : '';
const BOLD = useColor ? '\x1b[1m' : '';
const DIM = useColor ? '\x1b[2m' : '';
const RED = useColor ? '\x1b[31m' : '';
const GREEN = useColor ? '\x1b[32m' : '';
const YELLOW = useColor ? '\x1b[33m' : '';
const BLUE = useColor ? '\x1b[34m' : '';
const CYAN = useColor ? '\x1b[36m' : '';
const GRAY = useColor ? '\x1b[90m' : '';

export const colors = { RESET, BOLD, DIM, RED, GREEN, YELLOW, BLUE, CYAN, GRAY };

export const log = {
  info: (msg) => console.log(`${BLUE}ℹ${RESET} ${msg}`),
  success: (msg) => console.log(`${GREEN}✓${RESET} ${msg}`),
  warn: (msg) => console.log(`${YELLOW}⚠${RESET} ${msg}`),
  error: (msg) => console.log(`${RED}✗${RESET} ${msg}`),
  step: (msg) => console.log(`${CYAN}▸${RESET} ${msg}`),
  dim: (msg) => console.log(`${DIM}${msg}${RESET}`),
  raw: (msg) => console.log(msg),
};

/** 计算字符串显示宽度（CJK 字符按 2 列） */
export function displayWidth(text) {
  let width = 0;
  for (const ch of String(text)) {
    width += /[\u1100-\u115F\u2E80-\uA4CF\uAC00-\uD7A3\uF900-\uFAFF\uFE30-\uFE4F\uFF00-\uFF60\uFFE0-\uFFE6]/.test(ch) ? 2 : 1;
  }
  return width;
}

/** 按显示宽度右侧补空格 */
export function padDisplay(text, width) {
  const value = String(text);
  return value + ' '.repeat(Math.max(0, width - displayWidth(value)));
}

/** 打印横幅 */
export function banner(title) {
  const inner = `  ${title}`;
  const width = Math.max(displayWidth(inner) + 2, 52);
  const line = '─'.repeat(width);
  console.log(`\n${CYAN}${BOLD}╭${line}╮${RESET}`);
  console.log(`${CYAN}${BOLD}│${RESET}${BOLD}${padDisplay(inner, width)}${RESET}${CYAN}${BOLD}│${RESET}`);
  console.log(`${CYAN}${BOLD}╰${line}╯${RESET}\n`);
}

/**
 * 打印派生命名表
 * @param {{pascal:string, display:string, kebab:string, pascalNoDot:string, github:string}} names
 */
export function printDerivedNames(names) {
  const rows = [
    ['项目名 (PascalCase)', names.pascal],
    ['展示名', names.display],
    ['前端 namespace', names.kebab],
    ['Redis 前缀', `${names.pascalNoDot}:`],
    ['GitHub 仓库', names.github],
  ];
  console.log('');
  for (const [label, value] of rows) {
    console.log(`  ${GRAY}${padDisplay(label, 22)}${RESET}: ${GREEN}${value}${RESET}`);
  }
  console.log('');
}

/** 打印映射表预览 */
export function printMappingPreview(replacements) {
  console.log(`\n  ${DIM}─── 映射预览 ───────────────────────────────────${RESET}`);
  for (const [oldToken, newToken, desc] of replacements) {
    console.log(`  ${YELLOW}${padDisplay(oldToken, 22)}${RESET} → ${GREEN}${padDisplay(newToken, 22)}${RESET} ${GRAY}${desc}${RESET}`);
  }
  console.log(`  ${DIM}────────────────────────────────────────────────${RESET}\n`);
}

function toRelative(rootDir, filePath) {
  if (!rootDir) return filePath.replace(/\\/g, '/');
  return path.relative(rootDir, filePath).replace(/\\/g, '/');
}

/**
 * 打印执行前摘要（交互确认用）
 * @param {{rootDir:string, changedFiles:number, totalMatches:number, fileRenames:number, dirRenames:number}} stats
 */
export function printPlanSummary(stats) {
  console.log(`\n  ${BOLD}执行预览${RESET}`);
  console.log(`  ${GRAY}项目目录：    ${RESET}${stats.rootDir}`);
  console.log(`  ${GRAY}内容替换：    ${RESET}${stats.changedFiles} 个文件，${stats.totalMatches} 处匹配`);
  console.log(`  ${GRAY}文件重命名：  ${RESET}${stats.fileRenames} 个`);
  console.log(`  ${GRAY}文件夹重命名：${RESET}${stats.dirRenames} 个\n`);
}

/** 打印 dry-run 报告 */
export function printDryRunReport(stats) {
  console.log(`\n  ${YELLOW}[DRY RUN]${RESET} 将要执行的操作：\n`);
  console.log(`  ${GRAY}项目目录：    ${RESET}${stats.rootDir ?? '-'}`);
  console.log(`  ${GRAY}文件内容替换：${RESET}${stats.changedFiles} 个文件，${stats.totalMatches} 处匹配`);
  console.log(`  ${GRAY}文件重命名：  ${RESET}${stats.fileRenames} 个`);
  console.log(`  ${GRAY}文件夹重命名：${RESET}${stats.dirRenames} 个\n`);

  if (stats.details.length > 0) {
    console.log(`  ${DIM}─── 内容变更明细（前 20 个） ──${RESET}`);
    for (const d of stats.details.slice(0, 20)) {
      console.log(`    ${GREEN}${String(d.matchCount).padStart(3)}${RESET} 处  ${toRelative(stats.rootDir, d.file)}`);
    }
    if (stats.details.length > 20) {
      console.log(`    ${DIM}... 还有 ${stats.details.length - 20} 个文件${RESET}`);
    }
  }

  if (stats.fileRenamesList.length > 0) {
    console.log(`\n  ${DIM}─── 文件重命名明细 ──${RESET}`);
    for (const { from, to } of stats.fileRenamesList) {
      console.log(`    ${toRelative(stats.rootDir, from)}`);
      console.log(`    ${GRAY}→${RESET} ${GREEN}${toRelative(stats.rootDir, to)}${RESET}`);
    }
  }

  if (stats.dirRenamesList.length > 0) {
    console.log(`\n  ${DIM}─── 文件夹重命名明细 ──${RESET}`);
    for (const { from, to } of stats.dirRenamesList) {
      console.log(`    ${toRelative(stats.rootDir, from)}`);
      console.log(`    ${GRAY}→${RESET} ${GREEN}${toRelative(stats.rootDir, to)}${RESET}`);
    }
  }

  console.log(`\n  ${YELLOW}[DRY RUN]${RESET} 不会执行任何写操作。\n`);
}
