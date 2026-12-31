import test from 'node:test';
import assert from 'node:assert/strict';
import { promises as fs } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';

import {
  deriveNames,
  validatePascalName,
  validateGithubRepo,
  defaultGithubRepo,
} from '../src/names.js';
import {
  replaceContent,
  planReplacements,
  scanFiles,
  collectFileRenames,
  collectDirRenames,
} from '../src/fs.js';
import { findSlnx } from '../src/validate.js';

const TEST_DIR = path.dirname(fileURLToPath(import.meta.url));
const TOOL_DIR = path.resolve(TEST_DIR, '..');
const BIN = path.join(TOOL_DIR, 'bin.mjs');

function runCli(args, options = {}) {
  return spawnSync(process.execPath, [BIN, ...args], {
    encoding: 'utf8',
    env: { ...process.env, NO_COLOR: '1' },
    ...options,
  });
}

async function writeFiles(root, files) {
  for (const [rel, content] of Object.entries(files)) {
    const full = path.join(root, rel);
    await fs.mkdir(path.dirname(full), { recursive: true });
    await fs.writeFile(full, content, 'utf-8');
  }
}

const FIXTURE_FILES = {
  '.github/workflows/ci.yml': 'repo: qiect/Chet.Admin\nnamespace: chet-admin\n',
  'apps/admin-api/Chet.Admin.slnx': '<Solution><Project Path="Chet.Admin.Api.csproj" /></Solution>\n',
  'apps/admin-api/Dockerfile': 'image: chet-admin-api\ncontainer: chet-webapi\n',
  'apps/admin-api/src/Chet.Admin.Api/Chet.Admin.Api.csproj':
    '<Project><RootNamespace>Chet.Admin.Api</RootNamespace><AssemblyName>Chet.Admin.Api</AssemblyName></Project>\n',
  'apps/admin-web/chet-admin-mobile/package.json':
    '{"name":"chet-admin-mobile","display":"Chet Admin","redis":"ChetAdmin:","db":"Chet.Admin.db"}\n',
  'apps/admin-web/.env.development': 'VITE_APP_NAMESPACE=chet-admin\nVITE_APP_TITLE=Chet Admin\n',
  'apps/admin-web/apps/web-antd/.env': 'VITE_APP_NAMESPACE=chet-admin\nVITE_APP_TITLE=Chet Admin\n',
  'apps/admin-web/apps/web-antd/public/logo.svg': '<svg><title>Chet.Admin</title></svg>\n',
  'apps/admin-web/packages/config.test.ts.snap': 'exports[`title`] = `"Chet Admin"`;\n',
  'apps/admin-web/pnpm-lock.yaml': 'lockfile mentions Chet.Admin and chet-admin but must not change\n',
  'apps/admin-api/src/Chet.Admin.Api/logs/log-20261231.txt': 'Chet.Admin runtime log\n',
  'docs/guide.md': '# Chet.Admin\nTemplate: ChetWebApiTemplate\n',
  'node_modules/pkg/index.json': '{"name":"Chet.Admin"}\n',
  'tools/keep.txt': 'Chet.Admin\n',
};

async function makeFixture() {
  const root = await fs.mkdtemp(path.join(os.tmpdir(), 'chet-rename-'));
  await writeFiles(root, FIXTURE_FILES);
  return root;
}

async function cleanup(root) {
  await fs.rm(root, { recursive: true, force: true });
}

// ─── 命名派生与校验 ──────────────────────────────────────────

test('deriveNames 派生所有命名风格并过滤无意义映射', () => {
  const names = deriveNames('MyApp.Admin', 'acme/MyApp.Admin');
  assert.equal(names.pascal, 'MyApp.Admin');
  assert.equal(names.display, 'MyApp Admin');
  assert.equal(names.kebab, 'myapp-admin');
  assert.equal(names.pascalNoDot, 'MyAppAdmin');
  assert.equal(names.githubUser, 'acme');
  assert.equal(names.github, 'acme/MyApp.Admin');
  assert.equal(names.replacements.every(([o, n]) => o !== n), true);
  assert.equal(names.replacements[0][0], 'ChetWebApiTemplate');
});

test('validatePascalName 接受合法名称并拒绝非法输入', () => {
  assert.deepEqual(validatePascalName(' MyApp.Admin '), { ok: true, value: 'MyApp.Admin' });
  assert.equal(validatePascalName('MyApp').ok, true);
  assert.equal(validatePascalName('').ok, false);
  assert.equal(validatePascalName('my app').ok, false);
  assert.equal(validatePascalName('1App').ok, false);
  assert.equal(validatePascalName('My-App').ok, false);
  assert.equal(validatePascalName('MyApp..Admin').ok, false);
  assert.equal(validatePascalName('Chet.Admin').ok, false);
});

test('validateGithubRepo 与默认仓库推导', () => {
  assert.equal(defaultGithubRepo('MyApp.Admin'), 'myapp/MyApp.Admin');
  assert.equal(validateGithubRepo('acme/MyApp.Admin').ok, true);
  assert.equal(validateGithubRepo('').ok, false);
  assert.equal(validateGithubRepo('acme').ok, false);
  assert.equal(validateGithubRepo('a/b/c').ok, false);
  assert.equal(validateGithubRepo('acme/.hidden').ok, false);
});

// ─── 单遍替换 ────────────────────────────────────────────────

test('replaceContent 单遍替换，不二次替换新名称中的片段', () => {
  const res = replaceContent('Chet.Admin.Chet.Admin', [['Chet.Admin', 'Chet.Admin.Admin']]);
  assert.equal(res.content, 'Chet.Admin.Admin.Chet.Admin.Admin');
  assert.equal(res.matchCount, 2);
});

test('replaceContent 长 token 优先且忽略相同的映射', () => {
  const res = replaceContent('Chet.Admin and Chet', [
    ['Chet', 'X'],
    ['Chet.Admin', 'Y'],
    ['Same', 'Same'],
  ]);
  assert.equal(res.content, 'Y and X');
  assert.equal(res.matchCount, 2);
  const noop = replaceContent('Same', [['Same', 'Same']]);
  assert.equal(noop.changed, false);
});

test('findSlnx 在不存在时返回 null（回归修复）', async () => {
  const empty = await fs.mkdtemp(path.join(os.tmpdir(), 'chet-rename-empty-'));
  try {
    assert.equal(await findSlnx(empty), null);
  } finally {
    await cleanup(empty);
  }
});

// ─── 端到端 ──────────────────────────────────────────────────

test('dry-run 只预览不修改文件，且展示完整相对路径', async () => {
  const root = await makeFixture();
  try {
    const res = runCli(['--dry-run', '--name', 'MyApp.Admin', '--github', 'acme/MyApp.Admin', '--root', root]);
    assert.equal(res.status, 0, res.stderr + res.stdout);
    assert.match(res.stdout, /\[DRY RUN\]/);
    assert.match(res.stdout, /apps\/admin-api\/Chet\.Admin\.slnx/);
    assert.match(res.stdout, /apps\/admin-api\/src\/Chet\.Admin\.Api/);
    assert.match(res.stdout, /不会执行任何写操作/);

    // 未写入任何内容，也未重命名
    const pkg = await fs.readFile(path.join(root, 'apps/admin-web/chet-admin-mobile/package.json'), 'utf-8');
    assert.match(pkg, /chet-admin-mobile/);
    await fs.access(path.join(root, 'apps/admin-api/Chet.Admin.slnx'));
  } finally {
    await cleanup(root);
  }
});

test('端到端执行：内容、文件与文件夹全部完成重命名', async () => {
  const root = await makeFixture();
  try {
    const res = runCli(['--name', 'MyApp.Admin', '--github', 'acme/MyApp.Admin', '--root', root, '--no-build', '--yes']);
    assert.equal(res.status, 0, res.stderr + res.stdout);
    assert.match(res.stdout, /完成！新项目已就绪：MyApp\.Admin/);
    assert.match(res.stdout, /已跳过编译校验/);

    const read = (rel) => fs.readFile(path.join(root, rel), 'utf-8');

    assert.match(await read('.github/workflows/ci.yml'), /acme\/MyApp\.Admin/);
    assert.match(await read('.github/workflows/ci.yml'), /myapp-admin/);

    const slnx = await read('apps/admin-api/MyApp.Admin.slnx');
    assert.match(slnx, /MyApp\.Admin\.Api/);

    const csproj = await read('apps/admin-api/src/MyApp.Admin.Api/MyApp.Admin.Api.csproj');
    assert.match(csproj, /<RootNamespace>MyApp\.Admin\.Api<\/RootNamespace>/);

    const dockerfile = await read('apps/admin-api/Dockerfile');
    assert.match(dockerfile, /image: myapp-admin-api/);
    assert.match(dockerfile, /container: myapp-admin-api/);

    const pkg = await read('apps/admin-web/myapp-admin-mobile/package.json');
    assert.match(pkg, /"name":"myapp-admin-mobile"/);
    assert.match(pkg, /"display":"MyApp Admin"/);
    assert.match(pkg, /"redis":"MyAppAdmin:"/);
    assert.match(pkg, /"db":"MyApp\.Admin\.db"/);

    const env = await read('apps/admin-web/.env.development');
    assert.match(env, /VITE_APP_NAMESPACE=myapp-admin/);
    assert.match(env, /VITE_APP_TITLE=MyApp Admin/);

    const dotEnv = await read('apps/admin-web/apps/web-antd/.env');
    assert.match(dotEnv, /VITE_APP_NAMESPACE=myapp-admin/);
    assert.match(dotEnv, /VITE_APP_TITLE=MyApp Admin/);
    assert.match(await read('apps/admin-web/apps/web-antd/public/logo.svg'), /<title>MyApp\.Admin<\/title>/);
    assert.match(await read('apps/admin-web/packages/config.test.ts.snap'), /"MyApp Admin"/);

    const doc = await read('docs/guide.md');
    assert.match(doc, /# MyApp\.Admin/);
    assert.match(doc, /Template: MyAppAdmin/);

    // 跳过目录与锁文件保持不变
    assert.match(await read('node_modules/pkg/index.json'), /Chet\.Admin/);
    assert.match(await read('tools/keep.txt'), /Chet\.Admin/);
    assert.match(await read('apps/admin-web/pnpm-lock.yaml'), /Chet\.Admin/);
    assert.match(await read('apps/admin-api/src/MyApp.Admin.Api/logs/log-20261231.txt'), /Chet\.Admin/);

    // 旧路径已不存在
    await assert.rejects(fs.access(path.join(root, 'apps/admin-api/Chet.Admin.slnx')));
    await assert.rejects(fs.access(path.join(root, 'apps/admin-api/src/Chet.Admin.Api')));
    await assert.rejects(fs.access(path.join(root, 'apps/admin-web/chet-admin-mobile')));

    // 重复执行不会产生误伤
    const second = runCli(['--name', 'MyApp.Admin', '--github', 'acme/MyApp.Admin', '--root', root, '--no-build', '--yes']);
    assert.equal(second.status, 0, second.stderr + second.stdout);
    assert.match(second.stdout, /未发现需要替换的内容/);
  } finally {
    await cleanup(root);
  }
});

test('参数校验与帮助信息', () => {
  const help = runCli(['--help']);
  assert.equal(help.status, 0);
  assert.match(help.stdout, /--dry-run/);
  assert.match(help.stdout, /--no-build/);
  assert.match(help.stdout, /示例/);

  const version = runCli(['--version']);
  assert.equal(version.status, 0);
  assert.match(version.stdout.trim(), /^\d+\.\d+\.\d+$/);

  const unknown = runCli(['--bogus']);
  assert.equal(unknown.status, 1);
  assert.match(unknown.stdout, /未知参数: --bogus/);

  const missingValue = runCli(['--name']);
  assert.equal(missingValue.status, 1);
  assert.match(missingValue.stdout, /--name 缺少参数值/);

  const invalidName = runCli(['--name', 'bad-name', '--dry-run']);
  assert.equal(invalidName.status, 1);
  assert.match(invalidName.stdout, /格式不合法/);

  const sameName = runCli(['--name', 'Chet.Admin', '--dry-run']);
  assert.equal(sameName.status, 1);
  assert.match(sameName.stdout, /与原项目名相同/);

  const noTty = runCli([], { input: '' });
  assert.equal(noTty.status, 1);
  assert.match(noTty.stdout, /交互模式需要在终端中运行/);

  const missingRoot = runCli(['--name', 'MyApp.Admin', '--root', path.join(os.tmpdir(), 'chet-rename-not-exist-xyz'), '--dry-run']);
  assert.equal(missingRoot.status, 1);
  assert.match(missingRoot.stdout, /项目目录不存在/);
});

test('工作区有未提交更改时默认中止，dry-run 不受影响，--force 可继续', async (t) => {
  const gitCheck = spawnSync('git', ['--version'], { encoding: 'utf8' });
  if (gitCheck.status !== 0) {
    t.skip('当前环境没有 git');
    return;
  }

  const root = await makeFixture();
  try {
    const git = (args) => spawnSync('git', args, { cwd: root, encoding: 'utf8' });
    assert.equal(git(['init']).status, 0);
    assert.equal(git(['config', 'user.email', 'test@example.com']).status, 0);
    assert.equal(git(['config', 'user.name', 'Test']).status, 0);
    assert.equal(git(['add', '-A']).status, 0);
    assert.equal(git(['commit', '-m', 'init']).status, 0);

    // 修改一个已跟踪文件
    await fs.writeFile(path.join(root, 'docs/guide.md'), '# Chet.Admin modified\n', 'utf-8');

    const blocked = runCli(['--name', 'MyApp.Admin', '--root', root, '--no-build', '--yes']);
    assert.equal(blocked.status, 1);
    assert.match(blocked.stdout, /未提交更改/);
    assert.match(blocked.stdout, /已中止/);
    // 未做任何修改
    assert.match(await fs.readFile(path.join(root, 'docs/guide.md'), 'utf-8'), /modified/);
    await fs.access(path.join(root, 'apps/admin-api/Chet.Admin.slnx'));

    // dry-run 只读，即使工作区脏也能预览
    const dry = runCli(['--name', 'MyApp.Admin', '--root', root, '--dry-run']);
    assert.equal(dry.status, 0, dry.stderr + dry.stdout);
    assert.match(dry.stdout, /\[DRY RUN\]/);

    // --force 强制继续
    const forced = runCli(['--name', 'MyApp.Admin', '--root', root, '--no-build', '--yes', '--force']);
    assert.equal(forced.status, 0, forced.stderr + forced.stdout);
    await fs.access(path.join(root, 'apps/admin-api/MyApp.Admin.slnx'));
  } finally {
    await cleanup(root);
  }
});

test('编译失败时返回非零退出码并提示回滚方式', async (t) => {
  const dotnetCheck = spawnSync('dotnet', ['--version'], { encoding: 'utf8' });
  if (dotnetCheck.status !== 0) {
    t.skip('当前环境没有 dotnet');
    return;
  }
  const gitOk = spawnSync('git', ['--version'], { encoding: 'utf8' }).status === 0;
  if (!gitOk) {
    t.skip('当前环境没有 git');
    return;
  }

  const root = await makeFixture();
  try {
    // 让 slnx 引用一个不存在的项目，确保 dotnet build 失败
    await fs.writeFile(
      path.join(root, 'apps/admin-api/Chet.Admin.slnx'),
      '<Solution><Project Path="Chet.Admin.Missing.csproj" /></Solution>\n',
      'utf-8',
    );
    const git = (args) => spawnSync('git', args, { cwd: root, encoding: 'utf8' });
    assert.equal(git(['init']).status, 0);
    assert.equal(git(['config', 'user.email', 'test@example.com']).status, 0);
    assert.equal(git(['config', 'user.name', 'Test']).status, 0);
    assert.equal(git(['add', '-A']).status, 0);
    assert.equal(git(['commit', '-m', 'init']).status, 0);

    const res = runCli(['--name', 'MyApp.Admin', '--root', root, '--yes']);
    assert.equal(res.status, 1, res.stderr + res.stdout);
    assert.match(res.stdout, /重命名未完全成功：编译校验失败/);
    assert.match(res.stdout, /git reset --hard HEAD && git clean -fd/);
    await fs.access(path.join(root, 'apps/admin-api/MyApp.Admin.slnx'));
  } finally {
    await cleanup(root);
  }
});
