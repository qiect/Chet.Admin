/**
 * 命名风格派生、输入校验与替换映射表
 *
 * 核心原则：
 * 1. 用户只输入一个 PascalCase 名字（如 MyApp.Admin），自动派生所有风格
 * 2. 替换列表按 token 长度降序排列，避免短 token 破坏长 token
 * 3. 只替换完整的、确定的 token，不替换单独的 "Chet"
 */

/** 原项目名（新名称不能与它相同） */
export const ORIGINAL_NAME = 'Chet.Admin';

/**
 * 校验项目名称（PascalCase，允许点号分隔）
 * @param {string} input
 * @returns {{ok: true, value: string} | {ok: false, error: string}}
 */
export function validatePascalName(input) {
  const value = String(input ?? '').trim();
  if (!value) {
    return { ok: false, error: '项目名称不能为空' };
  }
  if (value.length > 64) {
    return { ok: false, error: '项目名称不能超过 64 个字符' };
  }
  const segments = value.split('.');
  const validSegment = /^[A-Za-z][A-Za-z0-9]*$/;
  if (!segments.every((s) => validSegment.test(s))) {
    return {
      ok: false,
      error: '格式不合法：需为 PascalCase，可含点号（如 MyApp.Admin），每段只能包含字母和数字且以字母开头',
    };
  }
  if (value === ORIGINAL_NAME) {
    return { ok: false, error: `新项目名称与原项目名相同（${ORIGINAL_NAME}），无需重命名` };
  }
  return { ok: true, value };
}

/**
 * 校验 GitHub 仓库路径（owner/repo）
 * @param {string} input
 * @returns {{ok: true, value: string} | {ok: false, error: string}}
 */
export function validateGithubRepo(input) {
  const value = String(input ?? '').trim();
  if (!value) {
    return { ok: false, error: 'GitHub 仓库地址不能为空' };
  }
  if (!/^[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+$/.test(value)) {
    return { ok: false, error: '格式不合法：应为 owner/repo（如 mycompany/MyApp.Admin）' };
  }
  const segments = value.split('/');
  if (segments.some((s) => s === '.' || s === '..' || s.startsWith('.') || s.endsWith('.'))) {
    return { ok: false, error: '格式不合法：仓库路径不能以点号开头或结尾' };
  }
  return { ok: true, value };
}

/**
 * 根据项目名推导默认 GitHub 仓库路径
 * @param {string} pascalInput
 * @returns {string}
 */
export function defaultGithubRepo(pascalInput) {
  const parts = pascalInput.split('.');
  return `${parts[0].toLowerCase()}/${pascalInput}`;
}

/**
 * 从 PascalCase 输入派生所有命名风格
 * @param {string} pascalInput  用户输入，如 "MyApp.Admin"
 * @param {string} githubRepo   GitHub 仓库路径，如 "mycompany/MyApp.Admin"
 * @returns {{pascal, display, kebab, pascalNoDot, githubUser, github} & {replacements: Array<[string,string,string]>}}
 */
export function deriveNames(pascalInput, githubRepo) {
  const parts = pascalInput.split('.'); // ['MyApp', 'Admin']
  const pascalNoDot = parts.join(''); // MyAppAdmin
  const githubUser = githubRepo.split('/')[0] || 'yourname';

  const names = {
    pascal: pascalInput, // MyApp.Admin
    display: parts.join(' '), // MyApp Admin
    kebab: parts.join('-').toLowerCase(), // myapp-admin
    pascalNoDot, // MyAppAdmin
    githubUser, // mycompany
    github: githubRepo, // mycompany/MyApp.Admin
  };

  // 替换映射表（按长度降序，避免子串冲突）
  // 每项 [oldToken, newToken, description]
  const replacements = [
    // --- 最长 / 最具体的 token 优先 ---
    ['ChetWebApiTemplate', names.pascalNoDot, '历史遗留值（文档中）'],
    ['qiect/Chet.Admin', names.github, 'GitHub 仓库路径'],
    ['Chet.Admin.db', `${names.pascal}.db`, '数据库文件名'],
    ['chet-admin-api', `${names.kebab}-api`, 'docker 镜像名'],

    // --- 中等长度 token ---
    ['chet-webapi', `${names.kebab}-api`, 'docker 容器名'],
    ['Chet.Admin', names.pascal, 'namespace / csproj / 路径'],
    ['Chet Admin', names.display, '展示名'],
    ['ChetAdmin:', `${names.pascalNoDot}:`, 'Redis InstanceName'],
    ['chet-redis', `${names.kebab}-redis`, 'docker 容器名'],
    ['chet-admin', names.kebab, '前端 namespace'],

    // --- 短 token 最后（单遍匹配下由长度保证优先）---
    ['ChetAdmin', names.pascalNoDot, 'Redis 前缀（无冒号）'],
    ['qiect', names.githubUser, 'GitHub 用户名'],
  ];

  // 过滤新旧相同的无意义映射，并确保长的 token 排在前面
  const effective = replacements
    .filter(([oldToken, newToken]) => oldToken !== newToken)
    .sort((a, b) => b[0].length - a[0].length);

  return { ...names, replacements: effective };
}
