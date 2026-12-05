const { chromium } = require("../../Evidencias_Estabilizacion_Tecnica_KronoSchool/node_modules/playwright");
const fs = require("fs");
const path = require("path");

const BASE = "https://kronoschool-qa.164.68.99.83.nip.io";
const PASS = process.env.KS_QA_PASS;
const OUT = path.join(__dirname, "despues");
if (!PASS) {
  console.error("KS_QA_PASS missing");
  process.exit(1);
}
fs.mkdirSync(OUT, { recursive: true });

const results = [];
function rec(id, status, note) {
  results.push({ id, status, note: note || "" });
  console.log(`${status}\t${id}\t${note || ""}`);
}

async function login(page, email) {
  await page.goto(BASE + "/Auth/Login", { waitUntil: "networkidle" });
  await page.fill("#Email", email);
  await page.fill("#passwordInput", PASS);
  await Promise.all([
    page.waitForNavigation({ waitUntil: "networkidle", timeout: 25000 }).catch(() => {}),
    page.click("#btnLogin")
  ]);
  await page.waitForTimeout(400);
}

(async () => {
  const browser = await chromium.launch({ channel: "msedge" }).catch(() => chromium.launch({ channel: "chrome" }));
  const context = await browser.newContext({ locale: "es-PA", viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
  const page = await context.newPage();

  await login(page, "qa.admin@kronoschool.test");
  await page.goto(BASE + "/Home/Index", { waitUntil: "networkidle" });
  await page.waitForTimeout(400);
  await page.screenshot({ path: path.join(OUT, "admin-home-desktop.png"), fullPage: true });

  const homeBits = await page.evaluate(() => {
    const cards = [...document.querySelectorAll(".ks-work-card")].map((a) => a.textContent.replace(/\s+/g, " ").trim());
    const banner = document.querySelector(".ks-qa-banner");
    const logo = document.querySelector(".ks-brand img");
    const rail = document.querySelector(".ks-rail");
    const br = banner ? banner.getBoundingClientRect() : null;
    const lr = logo ? logo.getBoundingClientRect() : null;
    return {
      cards,
      logoBelowBanner: !br || !lr ? false : lr.top >= br.bottom - 1,
      logoTop: lr ? lr.top : null,
      bannerBottom: br ? br.bottom : null,
      navOverflowX: rail ? rail.scrollWidth - rail.clientWidth > 2 : true,
      hasShell: !!document.querySelector(".ks-shell"),
      year: document.body.innerText.includes("2026"),
      trimester: document.body.innerText.includes("Trimestre")
    };
  });
  rec("HOME-01", homeBits.cards.some((c) => c.includes("Usuarios")) && homeBits.cards.some((c) => c.includes("Catálogo")) && homeBits.cards.some((c) => c.includes("Asignaciones")) && homeBits.cards.some((c) => c.includes("Reportes")) ? "PASS" : "FAIL", JSON.stringify(homeBits.cards));
  rec("NAV-01", homeBits.logoBelowBanner ? "PASS" : "FAIL", `logoTop=${homeBits.logoTop} bannerBottom=${homeBits.bannerBottom}`);
  rec("NAV-02", !homeBits.navOverflowX ? "PASS" : "FAIL", "rail overflow-x");
  rec("HOME-02", homeBits.year && homeBits.trimester ? "PASS" : "FAIL", "año y trimestre visibles");

  await page.goto(BASE + "/User/Index", { waitUntil: "networkidle", timeout: 45000 });
  await page.waitForTimeout(700);
  await page.screenshot({ path: path.join(OUT, "admin-users-desktop.png"), fullPage: true });

  const groupLabels = await page.evaluate(() => [...document.querySelectorAll("#groupFilter option")].map((o) => ({ v: o.value, t: o.textContent.trim() })));
  rec("USR-01", page.url().includes("/User") ? "PASS" : "FAIL", "users page");
  rec("USR-02", groupLabels.some((g) => g.t.includes("·") || g.t.length > 1) ? "PASS" : "FAIL", JSON.stringify(groupLabels.slice(0, 6)));

  async function typeSearch(value) {
    await page.fill("#searchInput", value);
    await page.locator("#searchInput").dispatchEvent("keyup");
    await page.waitForTimeout(400);
  }
  await typeSearch("qa.admin");
  const searchHit = await page.locator("#users-table tbody tr:visible").count();
  rec("USR-03", searchHit >= 1 && searchHit <= 5 ? "PASS" : "FAIL", `search rows=${searchHit}`);

  const teacherRows = await page.evaluate(() => {
    const $s = window.jQuery ? window.jQuery("#searchInput") : null;
    if ($s) {
      $s.val("");
      $s.trigger("keyup");
      window.jQuery("#roleFilter").val("Teacher").trigger("change");
    }
    return window.jQuery ? window.jQuery("#users-table tbody tr:visible").length : -1;
  });
  rec("USR-04", teacherRows >= 2 ? "PASS" : "FAIL", `teacher filter rows=${teacherRows}`);
  await page.evaluate(() => { if (window.jQuery) window.jQuery("#roleFilter").val("").trigger("change"); });

  const newBtn = page.locator("#btnNewUser");
  rec("USR-05", await newBtn.isVisible() ? "PASS" : "FAIL", "Nuevo usuario visible");
  await newBtn.click();
  await page.waitForTimeout(300);
  const drawerOpen = await page.locator("#ksUserDrawer.is-open").count();
  rec("USR-06", drawerOpen === 1 ? "PASS" : "FAIL", "drawer open");
  await page.screenshot({ path: path.join(OUT, "admin-users-drawer.png"), fullPage: true });

  const actionsVisible = await page.evaluate(() => {
    const btn = document.getElementById("btnCreateUser");
    if (!btn) return false;
    const r = btn.getBoundingClientRect();
    return r.bottom <= window.innerHeight + 2 && r.height > 0;
  });
  rec("USR-07", actionsVisible ? "PASS" : "FAIL", "botones de acción visibles");

  await page.keyboard.press("Tab");
  await page.keyboard.press("Escape");
  await page.waitForTimeout(200);
  const drawerClosed = await page.locator("#ksUserDrawer.is-open").count();
  rec("USR-08", drawerClosed === 0 ? "PASS" : "FAIL", "Escape cierra drawer");

  await newBtn.click();
  await page.waitForTimeout(200);
  await page.fill('[name="Name"]', "BloqueUno");
  await page.click("#ksUserDrawerCancel");
  await page.waitForTimeout(200);
  rec("USR-09", (await page.locator("#ksUserDrawer.is-open").count()) === 0 ? "PASS" : "FAIL", "Cancelar cierra sin guardar");

  await newBtn.click();
  await page.waitForTimeout(200);
  const stamp = Date.now().toString().slice(-6);
  const email = `qa.block1.${stamp}@kronoschool.test`;
  const doc = `QA-B1-${stamp}`;
  await page.fill('[name="Name"]', "BloqueUno");
  await page.fill('[name="LastName"]', "QA");
  await page.fill('[name="Email"]', email);
  await page.fill('[name="DocumentId"]', doc);
  await page.fill('[name="PasswordHash"]', "KsQa-Block1!");
  const roleValue = await page.evaluate(() => {
    const opt = [...document.querySelectorAll("#roleSelect option")].find((o) => /inspector/i.test(o.value + o.textContent));
    return opt ? opt.value : "";
  });
  if (roleValue) await page.selectOption("#roleSelect", roleValue);
  const createResp = page.waitForResponse((r) => r.url().includes("/User/CreateJson"), { timeout: 15000 }).catch(() => null);
  await page.click("#btnCreateUser");
  const cr = await createResp;
  let createNote = cr ? `${cr.status()} ${await cr.text().catch(() => "")}` : "no CreateJson";
  await page.waitForTimeout(800);
  const swalText = await page.locator(".swal2-html-container, .swal2-title").allTextContents().catch(() => []);
  if (await page.locator(".swal2-confirm").count()) {
    await page.click(".swal2-confirm", { force: true });
  }
  await page.waitForTimeout(1200);
  if (!page.url().includes("/User")) {
    await page.goto(BASE + "/User/Index", { waitUntil: "networkidle", timeout: 45000 });
  }
  await page.waitForTimeout(800);
  await typeSearch(email);
  const created = await page.locator("#users-table tbody").innerText();
  rec("USR-10", created.toLowerCase().includes("bloqueuno") || created.includes(email) ? "PASS" : "FAIL", `${createNote} | swal=${swalText.join(" ")} | table=${created.slice(0, 180)}`);

  if (await page.locator(".swal2-container").count()) {
    await page.click(".swal2-confirm", { force: true }).catch(() => {});
    await page.waitForTimeout(300);
  }
  const editBtn = page.locator("#users-table tbody tr:visible .btn-edit-user").first();
  if (await editBtn.count()) {
    await editBtn.click();
    await page.waitForTimeout(400);
    const last = page.locator('[name="LastName"]');
    await last.fill("QA-Edit");
    await page.click("#btnUpdateUser");
    await page.waitForTimeout(2500);
    if (await page.locator(".swal2-confirm").count()) await page.click(".swal2-confirm", { force: true });
    await page.waitForTimeout(1500);
    await page.goto(BASE + "/User/Index", { waitUntil: "networkidle", timeout: 45000 });
    await typeSearch(email);
    const edited = await page.locator("#users-table tbody").innerText();
    rec("USR-11", edited.includes("QA-Edit") ? "PASS" : "FAIL", "edit persist after reload");
  } else {
    rec("USR-11", "BLOCKED", "no edit button on created row");
  }

  await page.click("#epThemeToggle");
  await page.waitForTimeout(200);
  const dark = await page.evaluate(() => document.documentElement.getAttribute("data-theme") === "dark");
  await page.screenshot({ path: path.join(OUT, "admin-users-dark.png"), fullPage: true });
  rec("THEME-01", dark ? "PASS" : "FAIL", "dark theme");
  await page.click("#epThemeToggle");

  await page.setViewportSize({ width: 768, height: 1024 });
  await page.goto(BASE + "/Home/Index", { waitUntil: "networkidle" });
  await page.waitForTimeout(300);
  await page.screenshot({ path: path.join(OUT, "admin-home-tablet.png"), fullPage: true });
  rec("RSP-01", await page.locator("#ksMobileMenu").isVisible() ? "PASS" : "FAIL", "tablet menu");

  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(BASE + "/User/Index", { waitUntil: "networkidle", timeout: 45000 });
  await page.waitForTimeout(400);
  await page.screenshot({ path: path.join(OUT, "admin-users-mobile.png"), fullPage: true });
  await page.click("#btnNewUser");
  await page.waitForTimeout(300);
  const mobileActions = await page.evaluate(() => {
    const btn = document.getElementById("btnCreateUser");
    const r = btn.getBoundingClientRect();
    return r.bottom <= window.innerHeight + 8 && r.height > 0;
  });
  await page.screenshot({ path: path.join(OUT, "admin-users-drawer-mobile.png"), fullPage: true });
  rec("RSP-02", mobileActions ? "PASS" : "FAIL", "drawer actions on mobile");
  await page.keyboard.press("Escape");

  await context.clearCookies();
  await page.setViewportSize({ width: 1440, height: 900 });
  await login(page, "qa.superadmin@kronoschool.test");
  await page.goto(BASE + "/SuperAdmin/Index", { waitUntil: "networkidle" });
  await page.waitForTimeout(400);
  await page.screenshot({ path: path.join(OUT, "superadmin-home.png"), fullPage: true });
  const saNav = await page.evaluate(() => [...document.querySelectorAll(".ks-nav-link")].map((a) => a.textContent.replace(/\s+/g, " ").trim()));
  rec("SA-01", saNav.some((n) => n.includes("Directorio")) && saNav.some((n) => n.includes("Lista de escuelas")) ? "PASS" : "FAIL", saNav.join(" | "));
  const saOverflow = await page.evaluate(() => {
    const rail = document.querySelector(".ks-rail");
    return rail ? rail.scrollWidth - rail.clientWidth > 2 : true;
  });
  rec("SA-02", !saOverflow ? "PASS" : "FAIL", "superadmin nav overflow-x");

  await browser.close();
  const summary = { pass: results.filter((r) => r.status === "PASS").length, fail: results.filter((r) => r.status === "FAIL").length, blocked: results.filter((r) => r.status === "BLOCKED").length, results };
  fs.writeFileSync(path.join(__dirname, "resultados.json"), JSON.stringify(summary, null, 2));
  console.log(JSON.stringify(summary, null, 2));
  process.exit(summary.fail ? 1 : 0);
})().catch((err) => {
  console.error(err);
  process.exit(1);
});
