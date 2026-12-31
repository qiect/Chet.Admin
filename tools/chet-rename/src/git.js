/**
 * Git 状态检查与回滚辅助
 */
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';

const execFileAsync = promisify(execFile);

/**
 * 检查目录的 git 状态
 * @param {string} rootDir
 * @returns {Promise<{available: boolean, dirty: boolean, changes: string[]}>}
 */
export async function inspectGit(rootDir) {
  try {
    const { stdout } = await execFileAsync('git', ['status', '--porcelain'], {
      cwd: rootDir,
      windowsHide: true,
      maxBuffer: 10 * 1024 * 1024,
    });
    const changes = stdout
      .split('\n')
      .map((line) => line.replace(/\s+$/, ''))
      .filter(Boolean);
    return { available: true, dirty: changes.length > 0, changes };
  } catch {
    return { available: false, dirty: false, changes: [] };
  }
}

/**
 * 回滚到最近一次提交（仅应在执行前工作区干净的情况下调用）
 * @param {string} rootDir
 */
export async function rollbackGit(rootDir) {
  await execFileAsync('git', ['reset', '--hard', 'HEAD'], {
    cwd: rootDir,
    windowsHide: true,
    maxBuffer: 10 * 1024 * 1024,
  });
  await execFileAsync('git', ['clean', '-fd'], {
    cwd: rootDir,
    windowsHide: true,
    maxBuffer: 10 * 1024 * 1024,
  });
}
