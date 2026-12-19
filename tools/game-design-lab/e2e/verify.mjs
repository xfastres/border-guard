/**
 * 真实浏览器验证脚本（Playwright + 本机 Chrome）。
 *
 * 用法：
 *   npm run build && npm run e2e
 *
 * 验证内容：
 * - 5 个入口及其二级页面均可访问，没有控制台错误与页面异常；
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
  ['首页', '', '失落灵关 · 设计工作台'],
  ['剑谱', '我的剑诀', '我的剑诀'],
  ['剑谱', '构筑搭配', '构筑搭配'],
  ['剑谱', '组合技', '组合技'],
  ['剑谱', '进化关系', '进化关系与技能联动'],
  ['敌人与怪潮', '敌人管理', '敌人设计器'],
  ['敌人与怪潮', '首领设计', '敌人设计器'],
  ['敌人与怪潮', '怪潮编辑', '怪潮时间轴编辑器'],
  ['战斗分析', '分析结论', '战斗分析'],
  ['更多工具', '数值模型', '数值模型'],
  ['更多工具', '游戏基线', '已实现基线'],
  ['更多工具', '原始配置', '原始配置与校验'],
  ['更多工具', '备份恢复', '备份与恢复'],
  ['更多工具', '设置', '设置'],
];

const results = [];
const nav = (page, label) => page.locator('.primary-nav').getByRole('button', { name: label, exact: true });
const sub = (page, label) => page.locator('.subnav').getByRole('button', { name: label, exact: true });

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

  const preview = spawn(process.execPath, [join(ROOT, 'node_modules/vite/bin/vite.js'), 'preview', '--port', String(PORT), '--strictPort'], {
    cwd: ROOT,
    shell: false,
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
    page.setDefaultTimeout(15000);
    await page.getByTitle('跳过引导', { exact: true }).click();
    const primary = page.locator('.primary-nav-item');
    check('五个一级入口', (await primary.count()) === 5);
    for (const [group, label, title] of MODULES) {
      await nav(page, group).click();
      if (label) await sub(page, label).click();
      const heading = page.locator('main h1').first();
      await heading.waitFor();
      const h1 = (await heading.innerText()).trim();
      const active = label ? await page.locator('.subnav-item.active').innerText() : '';
      check('打开 ' + (label || group), h1 === title && active.trim() === label, h1);
      if (label === '进化关系') {
        await page.locator('main svg g text').first().waitFor({ state: 'attached' });
        check('联动图含实际节点', (await page.locator('main svg g text').count()) > 0);
      }
      if (label === '数值模型') {
        const chart = page.locator('main canvas').first();
        await chart.waitFor();
        check('数值图表具有有效尺寸', await chart.evaluate(c => c.width > 0 && c.height > 0));
      }
      await page.screenshot({ path: join(SHOT_DIR, 'module-' + (label || group) + '-1920x1080.png') });
    }

    await nav(page, '剑谱').click();
    const rows = page.locator('table.data tbody tr');
    const rowCount = await page.locator('table.data tbody tr').count();
    check('剑谱列表显示 114 条候选剑诀', rowCount === 114, `实际 ${rowCount} 行`);

    const search = page.locator('input[type="search"]').first();
    const firstName = (await rows.first().locator('.tech-name').innerText()).trim();
    await search.fill(firstName);
    await page.waitForTimeout(300);
    const filtered = await page.locator('table.data tbody tr').count();
    check('搜索能过滤列表', filtered > 0 && filtered < rowCount, `过滤后 ${filtered} 行`);
    await search.fill('');
    await page.waitForTimeout(250);
    check('清空搜索后恢复全部', (await page.locator('table.data tbody tr').count()) === rowCount);

    const school = page.locator('select').filter({ has: page.locator('option[value="all"]', { hasText: '全部门派' }) });
    await school.selectOption({ index: 1 });
    const subset = await rows.count();
    check('门派筛选缩小范围', subset > 0 && subset < rowCount);
    await school.selectOption('all');
    check('取消筛选恢复全部剑诀', (await rows.count()) === rowCount);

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

    // 验证同一条剑诀的保存与恢复，不依赖编辑后的排序位置。
    const persistInput = nameInput;
    const beforeReload = await persistInput.inputValue();
    await persistInput.fill(`${beforeReload}·持久化`);
    await page.waitForTimeout(200);

    const saveBtn = page.locator('.topbar-group button', { hasText: /保存/ }).first();
    await saveBtn.click();
    await page.getByRole('button', { name: '已保存', exact: true }).waitFor();

    await page.reload({ waitUntil: 'networkidle' });
    await nav(page, '剑谱').click();
    const changed = page.locator('table.data').getByText(beforeReload + '·持久化', { exact: true });
    await changed.waitFor();
    check('刷新后保留已编辑的剑诀', (await changed.count()) === 1);
    await changed.click();
    await nameInput.fill(beforeReload);
    await page.locator('.topbar-group button', { hasText: /保存/ }).first().click();
    await page.waitForTimeout(600);

    // ── 8. 数据分析中心：真实导入数据 ──────────────────────────────
    await nav(page, '战斗分析').click();
    await page.waitForTimeout(600);
    const analyticsText = await page.locator('.analytics-empty').innerText();
    check(
      '分析中心在没有导入数据时明确说明为空',
      /没有|暂无|导入|空/.test(analyticsText),
      analyticsText.slice(0, 60).replace(/\s+/g, ' '),
    );

    // ── 9. 多分辨率布局 ────────────────────────────────────────────
    for (const res of RESOLUTIONS) {
      await page.setViewportSize({ width: res.width, height: res.height });
      await nav(page, '首页').click();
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

      const navVisible = await primary.first().isVisible();
      check(`${res.name} 下导航可见`, navVisible);

      await page.screenshot({ path: join(SHOT_DIR, `overview-${res.name}.png`), fullPage: false });
    }

    // ── 10. 中文渲染 ───────────────────────────────────────────────
    await page.setViewportSize(RESOLUTIONS[0]);
    await nav(page, '剑谱').click();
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
