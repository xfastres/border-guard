/**
 * 真实浏览器验证脚本（Playwright + 本机 Chrome）。
 *
 * 用法：
 *   npm run build && npm run e2e
 *
 * 验证内容：
 * - 9 个模块都能打开，没有控制台错误与页面异常；
 * - 页面上显示的是真实数量（不是假数据）；
 * - 搜索 / 筛选 / 表单编辑 / 撤销 / 重做 / 标签页切换 / 刷新后持久化；
 * - 1920×1080、1600×900、1366×768 三种分辨率；
 * - 图表确实渲染出了 canvas。
 *
 * 产出：e2e/report.json 与 docs/screenshots/*.png
 */

import { spawn } from 'node:child_process';
import { mkdirSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { chromium } from 'playwright';

const ROOT = process.cwd();
const SHOT_DIR = join(ROOT, 'docs', 'screenshots');
const PORT = 4173;
const URL = `http://127.0.0.1:${PORT}/`;

const RESOLUTIONS = [
  { name: '1920x1080', width: 1920, height: 1080 },
  { name: '1600x900', width: 1600, height: 900 },
  { name: '1366x768', width: 1366, height: 768 },
];

const MODULES = [
  '项目总览',
  '已实现基线',
  '剑谱与技能',
  '构筑实验室',
  '敌人设计',
  '怪潮时间轴',
  '战斗数据分析',
  '数值模型',
  '配置管理',
];

const results = [];

/** 导航按钮里带数量徽标，因此按包含文本定位而不是精确名称。 */
function nav(page, label) {
  return page.locator('button.nav-item').filter({ hasText: label }).first();
}

const consoleErrors = [];
const pageErrors = [];

function check(name, ok, detail = '') {
  results.push({ name, ok: !!ok, detail });
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail ? ` — ${detail}` : ''}`);
}

async function waitForServer(url, timeoutMs = 30000) {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    try {
      const res = await fetch(url);
      if (res.ok) return;
    } catch {
      // 还没起来
    }
    await new Promise((r) => setTimeout(r, 300));
  }
  throw new Error(`预览服务在 ${timeoutMs}ms 内没有启动：${url}`);
}

async function main() {
  mkdirSync(SHOT_DIR, { recursive: true });

  const preview = spawn('npx', ['vite', 'preview', '--port', String(PORT), '--strictPort'], {
    cwd: ROOT,
    shell: true,
    stdio: 'pipe',
  });

  let browser;
  try {
    await waitForServer(URL);

    // 默认使用本机 Chrome；CI 里把 PLAYWRIGHT_CHANNEL 设为空字符串，改用 Playwright 自带的 Chromium。
    const channel =
      process.env.PLAYWRIGHT_CHANNEL === ''
        ? undefined
        : (process.env.PLAYWRIGHT_CHANNEL ?? 'chrome');
    browser = await chromium.launch({ channel, headless: true });
    const context = await browser.newContext({ viewport: RESOLUTIONS[0], deviceScaleFactor: 1 });
    const page = await context.newPage();

    page.on('console', (msg) => {
      if (msg.type() === 'error') consoleErrors.push(msg.text());
    });
    // 记录所有 4xx / 5xx 响应，便于定位「Failed to load resource」到底是哪个地址
    page.on('response', (res) => {
      if (res.status() >= 400) consoleErrors.push(`HTTP ${res.status()} ${res.url()}`);
    });
    page.on('pageerror', (err) => pageErrors.push(String(err)));

    await page.goto(URL, { waitUntil: 'networkidle' });
    await page.waitForSelector('button.nav-item', { timeout: 15000 });

    // ── 1. 初始载入 ────────────────────────────────────────────────
    check('应用完成载入并渲染导航', (await page.locator('button.nav-item').count()) === MODULES.length);

    const badgeCounts = await page.locator('button.nav-item .badge').allTextContents();
    check('导航显示真实内容数量', badgeCounts.length >= 4, `徽标：${badgeCounts.join(' / ')}`);

    // ── 2. 逐个模块打开 ────────────────────────────────────────────
    for (const label of MODULES) {
      await nav(page, label).click();
      await page.waitForTimeout(350);
      const h1 = await page.locator('h1').first().textContent();
      check(`模块可打开：${label}`, !!h1 && h1.trim().length > 0, `标题「${h1?.trim()}」`);
      await page.screenshot({ path: join(SHOT_DIR, `module-${label}-1920x1080.png`), fullPage: false });
    }

    // ── 3. 剑谱列表：真实数量、搜索、筛选 ───────────────────────────
    await nav(page, '剑谱与技能').click();
    await page.waitForTimeout(400);

    const rowCount = await page.locator('table.data tbody tr').count();
    check('剑谱列表显示 114 条候选剑诀', rowCount === 114, `实际 ${rowCount} 行`);

    const search = page.locator('input[type="search"]').first();
    await search.fill('迟影');
    await page.waitForTimeout(300);
    const filtered = await page.locator('table.data tbody tr').count();
    check('搜索能过滤列表', filtered > 0 && filtered < rowCount, `过滤后 ${filtered} 行`);
    await search.fill('');
    await page.waitForTimeout(250);
    check('清空搜索后恢复全部', (await page.locator('table.data tbody tr').count()) === rowCount);

    // ── 4. 表单编辑 + 撤销 / 重做 ──────────────────────────────────
    await page.locator('table.data tbody tr').first().click();
    await page.waitForTimeout(400);

    const nameInput = page.locator('.field', { hasText: '中文名称' }).locator('input').first();
    const originalName = await nameInput.inputValue();
    await nameInput.fill(`${originalName}（浏览器验证）`);
    await page.waitForTimeout(300);

    const editedName = await nameInput.inputValue();
    check('表单编辑生效', editedName.includes('浏览器验证'), `「${editedName}」`);

    const undoBtn = page.getByRole('button', { name: '撤销', exact: true });
    check('编辑后撤销按钮可用', await undoBtn.isEnabled());
    await undoBtn.click();
    await page.waitForTimeout(300);
    const afterUndo = await page
      .locator('.field', { hasText: '中文名称' })
      .locator('input')
      .first()
      .inputValue();
    check('撤销恢复原值', afterUndo === originalName, `「${afterUndo}」`);

    const redoBtn = page.getByRole('button', { name: '重做', exact: true });
    await redoBtn.click();
    await page.waitForTimeout(300);
    const afterRedo = await page
      .locator('.field', { hasText: '中文名称' })
      .locator('input')
      .first()
      .inputValue();
    check('重做恢复编辑值', afterRedo.includes('浏览器验证'), `「${afterRedo}」`);

    // 撤销回原值，避免把验证痕迹留在数据里
    await undoBtn.click();
    await page.waitForTimeout(300);

    // ── 5. 标签页切换（列表 / 装配 / 联动 / 组合技）─────────────────
    for (const tabName of ['动作槽装配', '技能联动', '组合技', '剑诀列表']) {
      const tab = page.getByRole('button', { name: tabName, exact: true }).first();
      if (await tab.count()) {
        await tab.click();
        await page.waitForTimeout(350);
        check(`标签页可切换：${tabName}`, true);
      } else {
        check(`标签页存在：${tabName}`, false, '未找到按钮');
      }
    }

    // ── 6. 联动图与图表渲染 ────────────────────────────────────────
    await page.getByRole('button', { name: '技能联动', exact: true }).first().click();
    await page.waitForTimeout(600);
    const svgCount = await page.locator('svg').count();
    check('技能联动图渲染出 SVG', svgCount > 0, `${svgCount} 个 svg`);

    await nav(page, '项目总览').click();
    await page.waitForTimeout(800);
    const canvasCount = await page.locator('canvas').count();
    check('总览页图表渲染出 canvas', canvasCount > 0, `${canvasCount} 个 canvas`);

    // ── 7. 保存与刷新后持久化 ──────────────────────────────────────
    await nav(page, '剑谱与技能').click();
    await page.waitForTimeout(300);
    await page.locator('table.data tbody tr').first().click();
    await page.waitForTimeout(300);
    const persistInput = page.locator('.field', { hasText: '中文名称' }).locator('input').first();
    const beforeReload = await persistInput.inputValue();
    await persistInput.fill(`${beforeReload}·持久化`);
    await page.waitForTimeout(200);

    const saveBtn = page.locator('.topbar-group button', { hasText: /保存/ }).first();
    await saveBtn.click();
    await page.waitForTimeout(800);

    await page.reload({ waitUntil: 'networkidle' });
    await page.waitForSelector('button.nav-item', { timeout: 15000 });
    await nav(page, '剑谱与技能').click();
    await page.waitForTimeout(400);
    const afterReload = await page.locator('table.data tbody tr').first().textContent();
    check('刷新后修改仍然存在（IndexedDB 持久化）', !!afterReload && afterReload.includes('持久化'), afterReload?.slice(0, 40));

    // 还原
    await page.locator('table.data tbody tr').first().click();
    await page.waitForTimeout(300);
    await page
      .locator('.field', { hasText: '中文名称' })
      .locator('input')
      .first()
      .fill(beforeReload);
    await page.waitForTimeout(200);
    await page.locator('.topbar-group button', { hasText: /保存/ }).first().click();
    await page.waitForTimeout(600);

    // ── 8. 数据分析中心：真实导入数据 ──────────────────────────────
    await nav(page, '战斗数据分析').click();
    await page.waitForTimeout(600);
    const analyticsText = await page.locator('.workspace').innerText();
    check(
      '分析中心在没有导入数据时明确说明为空',
      /没有|暂无|导入|空/.test(analyticsText),
      analyticsText.slice(0, 60).replace(/\s+/g, ' '),
    );

    // ── 9. 多分辨率布局 ────────────────────────────────────────────
    for (const res of RESOLUTIONS) {
      await page.setViewportSize({ width: res.width, height: res.height });
      await nav(page, '项目总览').click();
      await page.waitForTimeout(500);

      const overflow = await page.evaluate(() => {
        const doc = document.documentElement;
        return { scrollW: doc.scrollWidth, clientW: doc.clientWidth };
      });
      check(
        `${res.name} 下没有横向溢出`,
        overflow.scrollW <= overflow.clientW + 2,
        `scrollWidth=${overflow.scrollW} clientWidth=${overflow.clientW}`,
      );

      const navVisible = await page.locator('button.nav-item').first().isVisible();
      check(`${res.name} 下导航可见`, navVisible);

      await page.screenshot({ path: join(SHOT_DIR, `overview-${res.name}.png`), fullPage: false });
    }

    // ── 10. 中文渲染 ───────────────────────────────────────────────
    await page.setViewportSize(RESOLUTIONS[0]);
    await nav(page, '剑谱与技能').click();
    await page.waitForTimeout(400);
    const fontInfo = await page.evaluate(() => {
      const el = document.querySelector('h1');
      if (!el) return null;
      const cs = getComputedStyle(el);
      return { font: cs.fontFamily, text: el.textContent };
    });
    check('标题使用中文且字体族已解析', !!fontInfo && /[\u4e00-\u9fa5]/.test(fontInfo.text ?? ''), fontInfo?.font);

    // ── 11. 错误汇总 ───────────────────────────────────────────────
    check('全程没有控制台错误', consoleErrors.length === 0, consoleErrors.slice(0, 3).join(' | '));
    check('全程没有未捕获异常', pageErrors.length === 0, pageErrors.slice(0, 3).join(' | '));

    const failed = results.filter((r) => !r.ok);
    const report = {
      generatedAt: new Date().toISOString(),
      url: URL,
      resolutions: RESOLUTIONS.map((r) => r.name),
      total: results.length,
      passed: results.length - failed.length,
      failed: failed.length,
      consoleErrors,
      pageErrors,
      results,
      screenshots: readdirSync(SHOT_DIR).filter((f) => f.endsWith('.png')).sort(),
    };
    writeFileSync(join(ROOT, 'e2e', 'report.json'), JSON.stringify(report, null, 2), 'utf8');
    console.log(`\n合计 ${report.total} 项，通过 ${report.passed}，失败 ${report.failed}`);
    if (failed.length > 0) process.exitCode = 1;
  } finally {
    if (browser) await browser.close();
    preview.kill();
  }
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
