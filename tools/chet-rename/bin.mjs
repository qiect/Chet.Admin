#!/usr/bin/env node
/**
 * chet-rename — Chet.Admin 项目重命名工具
 *
 * 用法：
 *   node bin.mjs                                          交互式执行
 *   node bin.mjs --dry-run --name MyApp.Admin             只预览不写入
 *   node bin.mjs --name MyApp.Admin --github user/MyApp.Admin   非交互式
 */
import readline from 'node:readline';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { readFileSync, promises as fs } from 'node:fs';

import {
  deriveNames,
  validatePascalName,
  validateGithubRepo,
  defaultGithubRepo,
} from './src/names.js';
import {
  scanFiles,
  planReplacements,
  applyReplacementPlan,
  collectFileRenames,
  collectDirRenames,
  executeFileRenames,
  executeDirRenames,
} from './src/fs.js';
import { findSlnx, validateDotnetBuild } from './src/validate.js';
import { inspectGit, rollbackGit } from './src/git.js';
import {
  log,
  colors,
  banner,
  printDerivedNames,
  printMappingPreview,
  printPlanSummary,
  printDryRunReport,
} from './src/log.js';

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));
const DEFAULT_ROOT = path.resolve(SCRIPT_DIR, '..', '..');

let VERSION = '1.0.0';
try {
  VERSION = JSON.parse(readFileSync(path.join(SCRIPT_DIR, 'package.json'), 'utf-8')).version;
} catch {
  // 使用默认版本号
}

class UsageError extends Error {}

const HELP_TEXT = `chet-rename v${VERSION} — Chet.Admin 项目重命名工具

用法：
  node tools/chet-rename/bin.mjs                                  交互式执行
  node tools/chet-rename/bin.mjs --name MyApp.Admin               非交互式执行
  node tools/chet-rename/bin.mjs --dry-run --name MyApp.Admin     只预览，不写入

参数：
  --name <name>      新项目名（PascalCase，可含点，如 MyApp.Admin）
  --github <repo>    GitHub 仓库路径（owner/repo，默认 <首段小写>/<项目名>）
  --root <dir>       项目根目录（默认脚本上两级的仓库根目录）
  --dry-run          只分析并打印预览，不写入任何文件
  -y, --yes          跳过确认提示（自动化场景）
  --force            工作区存在未提交更改时仍继续
  --no-build         跳过 dotnet build 编译校验
  -h, --help         显示本帮助
  -v, --version      显示版本号

示例：
  node tools/chet-rename/bin.mjs --dry-run --name MyApp.Admin --github mycompany/MyApp.Admin
  node tools/chet-rename/bin.mjs --name MyApp.Admin --github mycompany/MyApp.Admin
`;

// ─── 参数解析 ────────────────────────────────────────────────

function parseArgs(argv) {
  const opts = {
    dryRun: false,
    yes: false,
    force: false,
    build: true,
    root: null,
    name: null,
    github: null,
    help: false,
    version: false,
  };
  const valueFlags = new Set(['name', 'github', 'root']);

  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === '-h' || arg === '--help') {
      opts.help = true;
      continue;
    }
    if (arg === '-v' || arg === '--version') {
      opts.version = true;
      continue;
    }
    if (arg === '-y' || arg === '--yes') {
      opts.yes = true;
      continue;
    }
    if (arg === '--dry-run') {
      opts.dryRun = true;
      continue;
    }
    if (arg === '--force') {
      opts.force = true;
      continue;
    }
    if (arg === '--no-build') {
      opts.build = false;
      continue;
    }
    if (arg.startsWith('--')) {
      const eq = arg.indexOf('=');
      const key = eq >= 0 ? arg.slice(2, eq) : arg.slice(2);
      if (!valueFlags.has(key)) {
        throw new UsageError(`未知参数: --${key}`);
      }
      let value = eq >= 0 ? arg.slice(eq + 1) : argv[++i];
      if (value === undefined || (eq < 0 && value.startsWith('--'))) {
        throw new UsageError(`--${key} 缺少参数值`);
      }
      value = value.trim();
      if (!value) {
        throw new UsageError(`--${key} 不能为空`);
      }
      opts[key] = value;
      continue;
    }
    throw new UsageError(`未知参数: ${arg}`);
  }
  return opts;
}

// ─── 交互式提问 ──────────────────────────────────────────────

function createPrompter() {
  const rl = readline.createInterface({ input: process.stdin, output: process.stdout });
  let closed = false;
  const close = () => {
    if (closed) return;
    closed = true;
    rl.close();
  };
  rl.on('SIGINT', () => {
    console.log('\n');
    log.warn('已取消');
    close();
    process.exit(130);
  });

  const ask = (question, defaultValue = '') =>
    new Promise((resolve) => {
      const hint = defaultValue ? ` ${colors.GRAY}(默认: ${defaultValue})${colors.RESET}` : '';
      rl.question(`${colors.GREEN}?${colors.RESET} ${question}${hint}: `, (answer) => {
        resolve((answer || '').trim() || defaultValue);
      });
    });

  const confirm = async (question, defaultValue = true) => {
    const answer = await ask(`${question} ${defaultValue ? '(Y/n)' : '(y/N)'}`);
    if (!answer) return defaultValue;
    return /^(y|yes)$/i.test(answer);
  };

  return { ask, confirm, close };
}

async function collectInteractive(prompter) {
  let pascal;
  for (;;) {
    const input = await prompter.ask('新项目名称 (PascalCase，可含点，如 MyApp.Admin)');
    const check = validatePascalName(input);
    if (check.ok) {
      pascal = check.value;
      break;
    }
    log.error(check.error);
  }

  const defaultGithub = defaultGithubRepo(pascal);
  let github;
  for (;;) {
    const input = await prompter.ask('GitHub 仓库地址 (如 user/MyApp.Admin)', defaultGithub);
    const check = validateGithubRepo(input);
    if (check.ok) {
      github = check.value;
      break;
    }
    log.error(check.error);
  }

  printDerivedNames(deriveNames(pascal, github));
  if (!(await prompter.confirm('确认以上信息？', true))) {
    log.warn('已取消');
    return null;
  }
  return { pascal, github };
}

function collectCli(opts) {
  const nameCheck = validatePascalName(opts.name);
  if (!nameCheck.ok) {
    throw new UsageError(nameCheck.error);
  }
  const githubInput = opts.github ?? defaultGithubRepo(nameCheck.value);
  const githubCheck = validateGithubRepo(githubInput);
  if (!githubCheck.ok) {
    throw new UsageError(githubCheck.error);
  }
  return { pascal: nameCheck.value, github: githubCheck.value };
}

// ─── 主流程 ──────────────────────────────────────────────────

async function main() {
  let opts;
  try {
    opts = parseArgs(process.argv.slice(2));
  } catch (e) {
    log.error(e.message);
    log.dim('使用 --help 查看用法');
    return 1;
  }

  if (opts.help) {
    console.log(HELP_TEXT);
    return 0;
  }
  if (opts.version) {
    console.log(VERSION);
    return 0;
  }

  banner(`Chet.Admin Project Renamer  v${VERSION}`);

  const interactive = !opts.name;
  let prompter = null;

  try {
    let info;
    if (interactive) {
      if (!process.stdin.isTTY) {
        throw new UsageError(
          '交互模式需要在终端中运行；非交互环境请使用 --name 参数，例如：node tools/chet-rename/bin.mjs --name MyApp.Admin --github owner/MyApp.Admin --dry-run',
        );
      }
      prompter = createPrompter();
      info = await collectInteractive(prompter);
      if (!info) return 0;
    } else {
      info = collectCli(opts);
    }

    const { pascal, github } = info;
    const names = deriveNames(pascal, github);
    printMappingPreview(names.replacements);

    const rootDir = path.resolve(opts.root ?? DEFAULT_ROOT);
    let rootStat;
    try {
      rootStat = await fs.stat(rootDir);
    } catch {
      throw new UsageError(`项目目录不存在: ${rootDir}`);
    }
    if (!rootStat.isDirectory()) {
      throw new UsageError(`目标不是目录: ${rootDir}`);
    }

    // 工作区保护：存在未提交更改时默认中止（dry-run 只读，不受影响）
    const git = await inspectGit(rootDir);
    if (git.dirty && !opts.force && !opts.dryRun) {
      log.warn(`检测到工作区有 ${git.changes.length} 处未提交更改：`);
      for (const line of git.changes.slice(0, 5)) {
        console.log(`    ${line}`);
      }
      if (git.changes.length > 5) {
        log.dim(`    ... 还有 ${git.changes.length - 5} 处`);
      }
      let proceed = false;
      if (interactive) {
        proceed = await prompter.confirm('继续会改动这些文件，且失败时无法自动回滚。仍要继续？', false);
      }
      if (!proceed) {
        log.error('已中止：请先提交或暂存更改后重试（自动化场景可加 --force 强制继续）');
        return 1;
      }
    }
    const wasClean = git.available && !git.dirty;

    log.step(`扫描项目目录: ${rootDir}`);
    const files = await scanFiles(rootDir);
    log.info(`找到 ${files.length} 个待检查文件`);

    log.step('分析内容替换与文件/文件夹重命名...');
    const plan = await planReplacements(files, names.replacements);
    const fileRenames = collectFileRenames(files, names.replacements);
    const dirRenames = await collectDirRenames(rootDir, names.replacements);
    log.info(
      `${plan.changedFiles} 个文件需修改（${plan.totalMatches} 处匹配），${fileRenames.length} 个文件、${dirRenames.length} 个文件夹需重命名`,
    );

    const stats = {
      rootDir,
      changedFiles: plan.changedFiles,
      totalMatches: plan.totalMatches,
      details: plan.details,
      fileRenames: fileRenames.length,
      fileRenamesList: fileRenames,
      dirRenames: dirRenames.length,
      dirRenamesList: dirRenames,
    };

    if (plan.changedFiles === 0 && fileRenames.length === 0 && dirRenames.length === 0) {
      log.warn('未发现需要替换的内容，项目可能已经重命名或名称未命中任何 token');
      return 0;
    }

    if (opts.dryRun) {
      printDryRunReport(stats);
      return 0;
    }

    printPlanSummary(stats);
    if (interactive && !opts.yes) {
      const ok = await prompter.confirm('确认执行以上改动？', true);
      if (!ok) {
        log.warn('已取消');
        return 0;
      }
    }

    if (plan.changedFiles > 0) {
      log.step('写入文件内容...');
      const written = await applyReplacementPlan(plan);
      log.success(`${written} 个文件已修改，${plan.totalMatches} 处替换`);
    }

    let failure = null;
    if (fileRenames.length > 0) {
      log.step('执行文件重命名...');
      const res = await executeFileRenames(fileRenames);
      log.success(`${res.renamed} 个文件已重命名`);
      if (res.failures.length > 0) {
        failure = `${res.failures.length} 个文件重命名失败`;
      }
    }
    if (dirRenames.length > 0) {
      log.step('执行文件夹重命名（叶子优先）...');
      const res = await executeDirRenames(dirRenames);
      log.success(`${res.renamed} 个文件夹已重命名`);
      if (!failure && res.failures.length > 0) {
        failure = `${res.failures.length} 个文件夹重命名失败`;
      }
    }

    const slnxPath = await findSlnx(rootDir);
    if (!failure && opts.build) {
      log.step('编译校验...');
      if (!slnxPath) {
        log.warn('未找到 .slnx 文件，跳过编译校验');
      } else {
        log.dim(`  校验: ${slnxPath}`);
        const result = await validateDotnetBuild(slnxPath);
        if (result.success) {
          log.success('编译通过，0 错误');
        } else if (result.unavailable) {
          log.warn(result.output);
          log.dim('已跳过编译校验');
        } else {
          log.error('编译失败，输出如下（前 30 行）：');
          console.log(result.output.split('\n').slice(0, 30).join('\n'));
          failure = '编译校验失败';
        }
      }
    } else if (!opts.build && !failure) {
      log.dim('已跳过编译校验 (--no-build)');
    }

    if (failure) {
      log.error(`重命名未完全成功：${failure}`);
      if (wasClean && git.available) {
        if (interactive && !opts.yes) {
          const rollback = await prompter.confirm('执行前工作区干净，是否立即回滚到重命名前状态？', true);
          if (rollback) {
            try {
              await rollbackGit(rootDir);
              log.success('已回滚到执行前状态');
            } catch (e) {
              log.error(`自动回滚失败: ${e.message}`);
              log.info('请手动执行：git reset --hard HEAD && git clean -fd');
            }
          } else {
            log.info('已跳过回滚，可手动执行：git reset --hard HEAD && git clean -fd');
          }
        } else {
          log.info('如需回滚，可执行：git reset --hard HEAD && git clean -fd');
        }
      } else {
        log.info('执行前工作区存在未提交更改（或不在 Git 仓库中），请手动检查并回滚相关文件');
      }
      return 1;
    }

    banner(`完成！新项目已就绪：${pascal}`);
    console.log('  下一步：');
    console.log(`    cd ${path.basename(rootDir)}`);
    if (slnxPath) {
      console.log(`    dotnet build ${path.relative(rootDir, slnxPath).replace(/\\/g, '/')}   # 后端编译`);
    }
    console.log('    cd apps/admin-web && pnpm install && pnpm dev:antd   # 前端启动');
    console.log('');
    return 0;
  } finally {
    prompter?.close();
  }
}

main()
  .then((code) => {
    process.exitCode = code;
  })
  .catch((e) => {
    if (e instanceof UsageError) {
      log.error(e.message);
      log.dim('使用 --help 查看用法');
    } else {
      log.error(e.message);
      if (process.env.DEBUG) {
        console.error(e.stack);
      } else {
        log.dim('设置环境变量 DEBUG=1 可查看完整堆栈');
      }
    }
    process.exitCode = 1;
  });
