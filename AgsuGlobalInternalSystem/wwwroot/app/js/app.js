(() => {
  const root = document.getElementById("root");
  const modalRoot = document.getElementById("modal-root");
  const toastRoot = document.getElementById("toast-root");
  const CATS = ["Bottle", "Cap", "Capsule", "Box", "Label", "Excise"];
  const today = () => new Date().toISOString().slice(0, 10);

  const state = {
    lang: localStorage.getItem("agsu.lang") || "az",
    screen: "boot", me: null, page: "dash", email: "", devOtp: null, cat: "Box", navGroup: null, menuOpen: false,
    whPartyId: null, finPartyId: null, payYear: 0, payMonth: 0, payablesYear: 0, payablesMonth: 0,
    kupajKind: "", kupajFrom: "", kupajTo: ""
  };

  const t = (k) => (I18N[state.lang] || I18N.az)[k] || k;
  const esc = (s) => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

  async function api(path, opt = {}) {
    const { headers: extra = {}, ...rest } = opt;
    const headers = { ...extra };
    if (rest.body && !(rest.body instanceof FormData) && !headers["Content-Type"])
      headers["Content-Type"] = "application/json";
    let res;
    try {
      res = await fetch(path, { credentials: "same-origin", headers, ...rest });
    } catch {
      throw new Error("Serverə qoşulmaq olmadı. Ünvan: " + location.origin);
    }
    if (res.status === 401) { state.me = null; state.screen = "login"; render(); throw new Error("auth"); }
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw new Error(data.message || "Xəta");
    return data;
  }

  function toast(msg, err) {
    toastRoot.innerHTML = `<div class="toast ${err ? "err" : ""}">${esc(msg)}</div>`;
    setTimeout(() => toastRoot.innerHTML = "", 2800);
  }
  function openModal(inner, wide) {
    modalRoot.innerHTML = `<div class="overlay"><div class="modal ${wide ? "wide" : ""}"><div class="modal-scroll">${inner}</div></div></div>`;
    modalRoot.querySelector(".overlay").addEventListener("click", e => { if (e.target.classList.contains("overlay")) closeModal(); });
    return modalRoot.querySelector(".modal");
  }
  function closeModal() { modalRoot.innerHTML = ""; }
  function confirmDialog(message) {
    return new Promise(resolve => {
      const host = document.createElement("div");
      host.className = "overlay confirm-ov";
      host.innerHTML = `<div class="modal" style="width:min(420px,100%)"><div class="modal-scroll">
        <h3>${t("delete")}</h3>
        <p class="mt">${esc(message)}</p>
        <div class="row mt">
          <button type="button" class="btn danger" id="yes">${t("delete")}</button>
          <button type="button" class="btn ghost" id="no">${t("cancel")}</button>
        </div>
      </div></div>`;
      document.body.appendChild(host);
      const done = (v) => { host.remove(); resolve(v); };
      host.querySelector("#yes").onclick = () => done(true);
      host.querySelector("#no").onclick = () => done(false);
      host.addEventListener("click", e => { if (e.target === host) done(false); });
    });
  }
  function langBar() {
    return `<div class="lang">
      <button data-lang="az" class="${state.lang === "az" ? "on" : ""}">AZ</button>
      <button data-lang="ru" class="${state.lang === "ru" ? "on" : ""}">RU</button></div>`;
  }
  function bindLang(el) {
    el.querySelectorAll("[data-lang]").forEach(b => b.onclick = () => {
      state.lang = b.dataset.lang; localStorage.setItem("agsu.lang", state.lang); render();
    });
  }
  const cancelBtn = () => `<button type="button" class="btn ghost" id="cx">${t("cancel")}</button>`;
  function debounce(fn, ms) {
    let id;
    return (...args) => {
      clearTimeout(id);
      id = setTimeout(() => fn(...args), ms);
    };
  }
  function attachTableMore(scope = root) {
    scope.querySelectorAll(".table-card").forEach(card => {
      if (card.querySelector(".table-more")) return;
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "table-more";
      btn.textContent = "···";
      btn.title = "Cədvəli genişləndir";
      btn.onclick = e => { e.stopPropagation(); card.classList.toggle("expanded"); };
      card.appendChild(btn);
    });
  }

  function loginView() {
    root.innerHTML = `<div class="auth-wrap"><div class="auth-card">
      <div class="row" style="justify-content:space-between"><div class="brand-login"><div class="brand-mark">AG</div><h1 class="logo">${t("brand")}</h1></div>${langBar()}</div>
      <p class="muted">${t("tagline")}</p>
      <form class="stack mt" id="login-form">
        <div><label>${t("email")}</label><input name="email" type="email" required value=""></div>
        <div><label>${t("password")}</label><input name="password" type="password" required value=""></div>
        <button class="btn" type="submit">${t("login")}</button>
      </form></div></div>`;
    bindLang(root);
    root.querySelector("#login-form").onsubmit = async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      try {
        const r = await api("/api/auth/login", { method: "POST", body: JSON.stringify({ email: fd.get("email"), password: fd.get("password") }) });
        state.email = r.email; state.devOtp = r.devOtp; state.screen = "otp"; render();
      } catch (err) { toast(err.message, true); }
    };
  }

  function otpView() {
    root.innerHTML = `<div class="auth-wrap"><div class="auth-card">
      <div class="row" style="justify-content:space-between"><h1 class="logo" style="font-size:22px">${t("otpTitle")}</h1>${langBar()}</div>
      <p class="muted">${t("otpHint")}</p>
      ${state.devOtp ? `<p class="devotp">Dev OTP: ${esc(state.devOtp)}</p>` : ""}
      <form class="stack mt" id="otp-form">
        <input class="otp" name="code" maxlength="4" inputmode="numeric" autofocus>
        <button class="btn">${t("confirm")}</button>
      </form></div></div>`;
    bindLang(root);
    root.querySelector("#otp-form").onsubmit = async (e) => {
      e.preventDefault();
      try {
        await api("/api/auth/otp", { method: "POST", body: JSON.stringify({ email: state.email, code: new FormData(e.target).get("code") }) });
        await loadMe(); state.screen = state.me?.factory ? "app" : "factory"; render();
      } catch (err) { toast(err.message, true); }
    };
  }

  function factoryView() {
    const fs = state.me?.factories || [];
    root.innerHTML = `<div class="auth-wrap"><div class="auth-card">
      <div class="row" style="justify-content:space-between"><h1 class="logo" style="font-size:22px">${t("factoryPick")}</h1>${langBar()}</div>
      <p class="muted">${t("factoryHint")}</p>
      <form class="stack mt" id="fac-form">
        <select name="factoryId">${fs.map(f => `<option value="${f.id}">${esc(f.name)}</option>`).join("")}</select>
        <button class="btn">${t("continue")}</button>
      </form></div></div>`;
    bindLang(root);
    root.querySelector("#fac-form").onsubmit = async (e) => {
      e.preventDefault();
      try {
        await api("/api/auth/factory", { method: "POST", body: JSON.stringify({ factoryId: Number(new FormData(e.target).get("factoryId")) }) });
        await loadMe(); state.screen = "app"; render();
      } catch (err) { toast(err.message, true); }
    };
  }

  const navGroups = [
    { id: "hr", title: "groupHr", items: [["dash", "dash"], ["employees", "employees"], ["payroll", "payroll"], ["staff", "staff"]] },
    { id: "fin", title: "groupFin", items: [["expenses", "expenses"], ["customers", "customers"], ["payables", "payables"], ["stats", "stats"]] },
    { id: "wh", title: "groupWh", items: [["parties", "parties"], ["warehouse", "warehouse"], ["kupaj", "kupaj"], ["production", "production"], ["finished", "finished"], ["returns", "returns"], ["factoryDebt", "factoryDebt"], ["sales", "sales"]] },
    { id: "sys", title: "groupSys", admin: true, items: [["users", "users"], ["factories", "factories"]] }
  ];
  const groupFor = (page) => navGroups.find(g => g.items.some(i => i[0] === page))?.id || "hr";
  const chev = `<svg class="chev" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M6 9l6 6 6-6"/></svg>`;
  const burgerIcon = `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M4 7h16M4 12h16M4 17h16"/></svg>`;

  const ic = (d) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
  const icons = {
    dash: ic('<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>'),
    employees: ic('<path d="M16 21v-2a4 4 0 0 0-4-4H7a4 4 0 0 0-4 4v2"/><circle cx="9.5" cy="7" r="3.5"/><path d="M21 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a3.5 3.5 0 0 1 0 6.75"/>'),
    payroll: ic('<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 10h18"/><path d="M8 15h2"/>'),
    staff: ic('<path d="M12 12a4 4 0 1 0-4-4 4 4 0 0 0 4 4z"/><path d="M4 21a8 8 0 0 1 16 0"/>'),
    expenses: ic('<path d="M12 1v22"/><path d="M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6"/>'),
    customers: ic('<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/>'),
    payables: ic('<rect x="3" y="6" width="18" height="13" rx="2"/><path d="M3 10h18"/><path d="M8 14h4"/>'),
    stats: ic('<path d="M4 19V9"/><path d="M12 19V5"/><path d="M20 19v-7"/>'),
    parties: ic('<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>'),
    warehouse: ic('<path d="M3 10 12 3l9 7v10a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1Z"/><path d="M9 21v-8h6v8"/>'),
    kupaj: ic('<path d="M8 3h8v4l3 4v10H5V11l3-4V3z"/><path d="M8 11h8"/>'),
    production: ic('<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.2A1.7 1.7 0 0 0 8 19.4a1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1A1.7 1.7 0 0 0 3.6 15a1.7 1.7 0 0 0-1.5-1H2a2 2 0 1 1 0-4h.2A1.7 1.7 0 0 0 3.6 9a1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1A1.7 1.7 0 0 0 8 4.6 1.7 1.7 0 0 0 9 3.1V3a2 2 0 1 1 4 0v.2a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1A1.7 1.7 0 0 0 20.4 9a1.7 1.7 0 0 0 1.5 1H22a2 2 0 1 1 0 4h-.2a1.7 1.7 0 0 0-1.5 1z"/>'),
    finished: ic('<path d="M21 8v13H3V8"/><path d="M1 4h22v4H1z"/><path d="M10 12h4"/>'),
    returns: ic('<path d="M3 12a9 9 0 1 0 3-6.7"/><path d="M3 4v5h5"/>'),
    factoryDebt: ic('<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>'),
    sales: ic('<circle cx="9" cy="19" r="2"/><circle cx="17" cy="19" r="2"/><path d="M3 5h2l2.5 10h11l2-6H7"/>'),
    users: ic('<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/>'),
    factories: ic('<rect x="3" y="10" width="7" height="11"/><rect x="14" y="6" width="7" height="15"/><path d="M10 10V6l4-3v3"/>')
  };

  function applyNavUi() {
    const app = root.querySelector(".app");
    if (app) app.classList.toggle("menu-on", !!state.menuOpen);
    root.querySelectorAll("[data-acc]").forEach(b => {
      const open = b.dataset.acc === state.navGroup;
      b.classList.toggle("open", open);
      root.querySelector(`[data-acc-items="${b.dataset.acc}"]`)?.classList.toggle("open", open);
    });
  }

  function shell(inner) {
    const f = state.me?.factory;
    const admin = state.me?.role === "Admin";
    if (!state.navGroup) state.navGroup = groupFor(state.page);
    const groups = navGroups.filter(g => !g.admin || admin);
    root.innerHTML = `<div class="app ${state.menuOpen ? "menu-on" : ""}">
      <div class="side-overlay" id="side-ov"></div>
      <aside class="side">
        <div class="brand">
          <div class="brand-mark">AG</div>
          <div><div class="logo">${t("brand")}</div><div class="muted brand-sub">${esc(f?.name || t("tagline"))}</div></div>
        </div>
        ${groups.map(g => {
          const open = state.navGroup === g.id;
          const items = g.items.map(([id, key]) =>
            `<button class="nav-btn ${state.page === id ? "on" : ""}" data-page="${id}">${icons[id] || ""}${t(key)}</button>`
          ).join("");
          return `<div class="nav-block">
            <button class="nav-acc ${open ? "open" : ""}" data-acc="${g.id}" type="button">
              <span>${t(g.title)}</span>${chev}
            </button>
            <div class="nav-items ${open ? "open" : ""}" data-acc-items="${g.id}">${items}</div>
          </div>`;
        }).join("")}
        <div class="factory-chip">
          <div class="muted">${esc(state.me?.email)}</div>
          <strong>${esc(f?.name || "—")}</strong>
          <div class="row">
            <button class="btn ghost tiny" id="switch-f">${t("factoryPick")}</button>
            <button class="btn ghost tiny" id="out">${t("logout")}</button>
          </div>
        </div>
      </aside>
      <section class="main">
        <div class="top">
          <div class="top-left">
            <button class="burger" id="burger" type="button" aria-label="Menu">${burgerIcon}</button>
            <div><h2>${t(state.page)}</h2><p class="muted page-sub">${esc(f?.name || "")}</p></div>
          </div>
          ${langBar()}
        </div>
        <div id="page">${inner}</div>
      </section>
    </div>`;
    bindLang(root);
    root.querySelectorAll("[data-page]").forEach(b => b.onclick = () => {
      if (b.dataset.page === "warehouse") state.whPartyId = null;
      if (b.dataset.page === "finished") state.finPartyId = null;
      state.page = b.dataset.page;
      state.navGroup = groupFor(state.page);
      state.menuOpen = false;
      render();
    });
    root.querySelectorAll("[data-acc]").forEach(b => b.onclick = () => {
      state.navGroup = state.navGroup === b.dataset.acc ? "" : b.dataset.acc;
      applyNavUi();
    });
    root.querySelector("#burger")?.addEventListener("click", () => { state.menuOpen = !state.menuOpen; applyNavUi(); });
    root.querySelector("#side-ov")?.addEventListener("click", () => { state.menuOpen = false; applyNavUi(); });
    root.querySelector("#out").onclick = async () => { await api("/api/auth/logout", { method: "POST" }); state.me = null; state.screen = "login"; render(); };
    root.querySelector("#switch-f").onclick = () => { state.screen = "factory"; state.menuOpen = false; render(); };
    attachTableMore();
  }

  async function loadMe() { state.me = await api("/api/auth/me"); }

  async function pageDash() {
    const d = await api("/api/dashboard");
    shell(`<div class="cards">
      <div class="card"><div class="k">${t("empCount")}</div><div class="v">${d.empCount}</div></div>
      <div class="card"><div class="k">${t("payrollPaid")}</div><div class="v">${esc(d.payrollPaidAzn)} ₼</div></div>
      <div class="card click" data-go="expenses"><div class="k">${t("expenseTotal")}</div><div class="v">${esc(d.expenseAzn)} ₼</div></div>
      <div class="card click" data-go="customers"><div class="k">${t("debtTotal")}</div><div class="v warn">${esc(d.debtAzn)} ₼</div></div>
      <div class="card click" data-go="staff"><div class="k">${t("staff")}</div><div class="v">${esc(d.staffAzn)} ₼</div></div>
      <div class="card click" data-go="warehouse"><div class="k">${t("lowStock")}</div><div class="v ${d.rawLow ? "bad" : ""}">${d.rawLow}</div></div>
      <div class="card click" data-go="production"><div class="k">${t("loans")}</div><div class="v">${d.openLoans}</div></div>
      <div class="card"><div class="k">${t("dueSoon")}</div><div class="v">${d.dueSoon}</div></div>
    </div>`);
    root.querySelectorAll("[data-go]").forEach(c => c.onclick = () => {
      state.page = c.dataset.go;
      state.navGroup = groupFor(state.page);
      state.menuOpen = false;
      render();
    });
  }

  async function pageEmployees() {
    const rows = await api("/api/employees");
    shell(`<div class="toolbar"><button class="btn" id="add">${t("add")}</button></div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("lastName")}</th><th>${t("firstName")}</th><th>${t("fatherName")}</th>
        <th>${t("fin")}</th><th>${t("serial")}</th><th>${t("phone")}</th><th>${t("hireDate")}</th><th class="col-act"></th>
      </tr></thead><tbody>
      ${rows.map(r => `<tr>
        <td>${esc(r.lastName)}</td><td>${esc(r.firstName)}</td><td>${esc(r.fatherName)}</td>
        <td>${esc(r.fin)}</td><td>${esc(r.serialNumber)}</td><td>${esc(r.phone)}</td><td>${esc(r.hireDate)}</td>
        <td class="col-act"><button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
            <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button></td>
      </tr>`).join("") || `<tr><td colspan="8" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>`);
    const openEmp = (row) => {
      const m = openModal(`<h3>${row ? t("edit") : t("add")}</h3>
        <form class="stack mt" id="ef">
          <div class="grid2">
            <div><label>${t("firstName")}</label><input name="firstName" required value="${esc(row?.firstName || "")}"></div>
            <div><label>${t("lastName")}</label><input name="lastName" required value="${esc(row?.lastName || "")}"></div>
            <div><label>${t("fatherName")}</label><input name="fatherName" required value="${esc(row?.fatherName || "")}"></div>
            <div><label>${t("fin")}</label><input name="fin" required maxlength="7" value="${esc(row?.fin || "")}"></div>
            <div><label>${t("serial")}</label><input name="serialNumber" required value="${esc(row?.serialNumber || "")}"></div>
            <div><label>${t("phone")}</label><input name="phone" required value="${esc(row?.phone || "")}"></div>
          </div>
          <div><label>${t("hireDate")}</label><input name="hireDate" type="date" required value="${esc(row?.hireDate || "")}"></div>
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ef").onsubmit = async (e) => {
        e.preventDefault();
        const fd = Object.fromEntries(new FormData(e.target).entries());
        try {
          if (row) await api("/api/employees/" + row.id, { method: "PUT", body: JSON.stringify(fd) });
          else await api("/api/employees", { method: "POST", body: JSON.stringify(fd) });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#add").onclick = () => openEmp(null);
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openEmp(rows.find(x => x.id == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
      if (!confirm(t("delete") + "?")) return;
      await api("/api/employees/" + b.dataset.del, { method: "DELETE" }); render();
    });
  }

  async function pagePayroll() {
    if (!state.payYear) {
      const now = new Date();
      state.payYear = now.getFullYear();
      state.payMonth = now.getMonth() + 1;
    }
    const data = await api(`/api/payroll?year=${state.payYear}&month=${state.payMonth}`);
    const emps = await api("/api/employees");
    const monthName = t("m" + state.payMonth);
    const prevNotice = (data.prevUnpaid || []).length
      ? `<div class="notice"><strong>${t("prevUnpaidNotice")}</strong>
          <div>${t("prevUnpaidHint")}</div>
          <ul>${data.prevUnpaid.map(x => `<li>${esc(x.fullName)} — ${esc(x.remainingAzn)} ₼</li>`).join("")}</ul>
        </div>`
      : "";
    shell(`${prevNotice}
      <div class="toolbar">
        <button class="btn" id="as">${t("assignSalary")}</button>
        <label>${t("year")}</label>
        <input id="pay-year" type="number" min="2000" max="2100" value="${state.payYear}">
        <label>${t("month")}</label>
        <select id="pay-month">${[1,2,3,4,5,6,7,8,9,10,11,12].map(n =>
          `<option value="${n}" ${state.payMonth === n ? "selected" : ""}>${t("m" + n)}</option>`).join("")}</select>
        <button class="btn ghost" id="pay-apply">${t("apply")}</button>
      </div>
      <p class="muted">${esc(state.payYear)} ${esc(monthName)} — ${t("payMonthHint")}</p>
      <div class="cards">
        <div class="card"><div class="k">${t("assigned")}</div><div class="v">${esc(data.totals.assignedAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("cashPaid")}</div><div class="v ok">${esc(data.totals.cashAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("advance")}</div><div class="v ok">${esc(data.totals.advanceAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("productPaid")}</div><div class="v ok">${esc(data.totals.inKindAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("deductions")}</div><div class="v bad">${esc(data.totals.deductionsAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("remaining")}</div><div class="v ${Number(data.totals.remainingAzn) > 0 ? "warn" : "ok"}">${esc(data.totals.remainingAzn)} ₼</div></div>
      </div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("employees")}</th><th>${t("assigned")}</th><th>${t("advance")}</th><th>${t("deductions")}</th>
        <th>${t("cash")}</th><th>${t("inKind")}</th><th>${t("remaining")}</th><th></th>
      </tr></thead><tbody>
      ${data.rows.map(r => `<tr>
        <td><button class="btn ghost tiny" data-h="${r.employeeId}">${esc(r.fullName)}</button></td>
        <td class="money">${esc(r.assignedAzn)}</td><td class="money">${esc(r.advanceAzn)}</td>
        <td class="money">${esc(r.deductionsAzn)}</td><td class="money">${esc(r.cashAzn)}</td>
        <td class="money">${esc(r.inKindAzn)}</td>
        <td class="money ${Number(r.remainingAzn) > 0 ? "warn" : "ok"}">${esc(r.remainingAzn)}</td>
        <td>${r.hasAssignment
          ? `<div class="pay-actions">
               <button class="btn tiny" data-p="${r.employeeId}">${t("pay")}</button>
               <button class="btn ghost tiny" data-d="${r.employeeId}">${t("deduct")}</button>
             </div>`
          : `<span class="muted">${t("needSalaryFirst")}</span>`}</td>
      </tr>`).join("") || `<tr><td colspan="8" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>`);
    root.querySelector("#pay-apply").onclick = () => {
      state.payYear = Number(root.querySelector("#pay-year").value) || state.payYear;
      state.payMonth = Number(root.querySelector("#pay-month").value) || state.payMonth;
      render();
    };
    const empOpts = emps.map(e => `<option value="${e.id}">${esc(e.fullName)}</option>`).join("");
    const assignModal = (pre, after) => {
      const locked = pre?.employeeId;
      const existing = pre?.id ? pre : (pre?.employeeId ? data.rows.find(r => r.employeeId == pre.employeeId && r.hasAssignment) : null);
      const isUpdate = !!(pre?.id || existing?.hasAssignment);
      const modeVal = pre?.mode || existing?.mode || "Monthly";
      const empField = locked
        ? `<input type="hidden" name="employeeId" value="${pre.employeeId}"><p class="muted">${esc(pre.fullName || "")}</p>`
        : `<label>${t("employees")}</label><select name="employeeId">${empOpts}</select>`;
      const title = pre?.isIncrease ? t("salaryRaise") : (isUpdate ? t("updateSalary") : t("assignSalary"));
      const m = openModal(`<h3>${title}</h3>
        ${pre?.isIncrease ? `<p class="muted">${t("salaryRaiseHint")}</p>` : ""}
        <form id="af" class="stack mt">
          ${empField}
          <div class="grid2">
            <div><label>${t("mode")}</label><select name="mode">
              <option value="Monthly" ${modeVal === "Daily" ? "" : "selected"}>${t("monthly")}</option>
              <option value="Daily" ${modeVal === "Daily" ? "selected" : ""}>${t("daily")}</option>
            </select></div>
            <div><label id="sal-lab">${modeVal === "Daily" ? t("dailySalary") : t("monthlySalary")}</label><input name="salaryAzn" type="number" step="0.01" value="${esc(pre?.salaryAzn || existing?.salaryAzn || existing?.assignedAzn || "20.00")}"></div>
            <div id="days-wrap" style="display:${modeVal === "Daily" ? "block" : "none"}"><label>${t("days")}</label><input name="workedDays" type="number" min="1" value="${pre?.workedDays ?? existing?.workedDays ?? 1}"></div>
          </div>
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      const syncMode = () => {
        const daily = m.querySelector("[name=mode]").value === "Daily";
        m.querySelector("#sal-lab").textContent = daily ? t("dailySalary") : t("monthlySalary");
        m.querySelector("#days-wrap").style.display = daily ? "block" : "none";
      };
      m.querySelector("[name=mode]").onchange = syncMode;
      const sel = m.querySelector("[name=employeeId]");
      if (sel && sel.tagName === "SELECT") {
        const syncEmp = () => {
          const row = data.rows.find(r => r.employeeId == sel.value);
          const h = m.querySelector("h3");
          if (h) h.textContent = row?.hasAssignment ? t("updateSalary") : t("assignSalary");
          if (row?.hasAssignment) {
            if (row.salaryAzn) m.querySelector("[name=salaryAzn]").value = row.salaryAzn;
            const days = m.querySelector("[name=workedDays]");
            if (days && row.workedDays) days.value = row.workedDays;
            if (row.mode) {
              m.querySelector("[name=mode]").value = row.mode;
              syncMode();
            }
          }
        };
        sel.onchange = syncEmp;
        syncEmp();
      }
      m.querySelector("#cx").onclick = () => { closeModal(); after?.cancel?.(); };
      m.querySelector("#af").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const body = JSON.stringify({
          employeeId: Number(fd.get("employeeId")),
          mode: fd.get("mode"), salaryAzn: Money.parse(fd.get("salaryAzn")), workedDays: Number(fd.get("workedDays") || 1),
          hasAdvance: false, advanceAzn: 0
        });
        try {
          await api("/api/payroll/assign", { method: "POST", body });
          closeModal(); toast("OK");
          if (after?.saved) await after.saved();
          else render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#as").onclick = () => assignModal();
    const payModal = async (id, pre, after) => {
      let row = data.rows.find(r => r.employeeId == id);
      try {
        const fresh = await api(`/api/payroll?employeeId=${id}&year=${state.payYear}&month=${state.payMonth}`);
        if (fresh.rows?.[0]) row = fresh.rows[0];
      } catch { /* use table row */ }
      if (!row?.hasAssignment) { toast(t("needSalaryFirst"), true); return; }
      const defaultDate = pre?.paidAt || `${state.payYear}-${String(state.payMonth).padStart(2, "0")}-${String(Math.min(new Date().getDate(), 28)).padStart(2, "0")}`;
      const m = openModal(`<h3>${pre?.id ? t("edit") : t("pay")}</h3>
        <p class="muted">${t("payRemainHint")}</p>
        <div class="notice" id="pay-prev" style="display:none"></div>
        <div class="pay-snap cards">
          <div class="card"><div class="k">${t("monthDue")}</div><div class="v" id="pay-asg">${esc(row.assignedAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("remaining")}</div><div class="v warn" id="pay-rem">${esc(row.remainingAzn)} ₼</div></div>
        </div>
        <button type="button" class="btn ghost" id="raise">${t("salaryRaise")}</button>
        <form id="pf" class="stack mt">
          <label>${t("date")}</label><input name="paidAt" type="date" value="${esc(defaultDate)}">
          <label class="check-card"><input type="checkbox" name="isAdvance" ${pre?.isAdvance ? "checked" : ""}>
            <span>${t("isAdvance")}<small>${t("isAdvanceHint")}</small></span></label>
          <label>${t("cash")}</label><input name="cashAzn" type="number" step="0.01" value="${esc(pre?.cashAzn || "0")}">
          <div class="grid2">
            <div><label>${t("productName")}</label><input name="productName" value="${esc(pre?.productName || "")}"></div>
            <div><label>${t("qty")}</label><input name="productQty" type="number" step="0.0001" value="${esc(pre?.productQty ?? 0)}"></div>
            <div><label>${t("unit")}</label><input name="productUnitAzn" type="number" step="0.01" value="${esc(pre?.productUnitAzn || "0")}"></div>
          </div>
          <div class="live-total" id="lt">${t("total")}: 0.00 ₼</div>
          <label>${t("note")}</label><input name="note" value="${esc(pre?.note || "")}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      let remainQ = Number(row.remainingQepik) || 0;
      let dueYear = state.payYear;
      let dueMonth = state.payMonth;
      const oldPay = pre?.id
        ? Money.fromAzn(pre.cashAzn) + Money.fromAzn(pre.inKindAzn)
        : 0;
      const oldMonth = pre?.paidAt ? pre.paidAt.slice(0, 7) : "";
      const upd = () => {
        const cash = Money.fromAzn(m.querySelector("[name=cashAzn]").value);
        const kind = Money.lineTotal(m.querySelector("[name=productUnitAzn]").value, m.querySelector("[name=productQty]").value);
        const paidAt = m.querySelector("[name=paidAt]").value || "";
        const addBack = pre?.id && paidAt.slice(0, 7) === oldMonth ? oldPay : 0;
        const left = remainQ + addBack - cash - kind;
        m.querySelector("#lt").textContent = `${t("total")}: ${Money.fmt(cash + kind)} · ${t("afterPayRemain")}: ${Money.fmt(left)}`;
        m.querySelector("#lt").classList.toggle("warn", left < 0);
        const remEl = m.querySelector("#pay-rem");
        remEl.textContent = Money.fmt(left).replace(" ₼", "") + " ₼";
        remEl.className = "v " + (left > 0 ? "warn" : "ok");
      };
      const loadDue = async () => {
        const at = m.querySelector("[name=paidAt]").value;
        if (!at) return;
        try {
          const due = await api(`/api/payroll/due?employeeId=${id}&at=${at}`);
          remainQ = Number(due.remainingQepik) || 0;
          dueYear = due.year;
          dueMonth = due.month;
          m.querySelector("#pay-asg").textContent = due.assignedAzn + " ₼";
          const prev = m.querySelector("#pay-prev");
          if (Number(due.prevRemainingQepik) > 0) {
            prev.style.display = "";
            prev.innerHTML = `<strong>${t("prevUnpaidNotice")}</strong>${esc(due.prevYear)} ${t("m" + due.prevMonth)} — ${esc(due.prevRemainingAzn)} ₼. ${t("prevUnpaidHint")}`;
          } else {
            prev.style.display = "none";
            prev.innerHTML = "";
          }
          upd();
        } catch (err) { toast(err.message, true); }
      };
      m.querySelectorAll("input").forEach(i => i.oninput = upd);
      m.querySelector("[name=paidAt]").onchange = loadDue;
      await loadDue();
      m.querySelector("#raise").onclick = () => {
        assignModal({
          employeeId: id,
          fullName: row.fullName,
          id: row.assignmentId,
          mode: row.mode,
          salaryAzn: row.salaryAzn || row.assignedAzn,
          workedDays: row.workedDays,
          isIncrease: true
        }, {
          saved: async () => {
            if (after?.saved) await after.saved();
            else await render();
            await payModal(id, pre, after);
          },
          cancel: () => payModal(id, pre, after)
        });
      };
      m.querySelector("#cx").onclick = () => { closeModal(); after?.cancel?.(); };
      m.querySelector("#pf").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const body = JSON.stringify({
          employeeId: id, paidAt: fd.get("paidAt"), cashAzn: Money.parse(fd.get("cashAzn")),
          productName: fd.get("productName"), productQty: Money.parse(fd.get("productQty")),
          productUnitAzn: Money.parse(fd.get("productUnitAzn")), note: fd.get("note"),
          isAdvance: m.querySelector("[name=isAdvance]")?.checked === true
        });
        try {
          const saved = pre?.id
            ? await api("/api/payroll/payments/" + pre.id, { method: "PUT", body })
            : await api("/api/payroll/pay", { method: "POST", body });
          closeModal();
          toast(`${t("afterPayRemain")}: ${saved.remainingAzn} ₼`);
          state.payYear = dueYear;
          state.payMonth = dueMonth;
          if (after?.saved) await after.saved();
          else render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const dedModal = (id, pre, after) => {
      const m = openModal(`<h3>${pre?.id ? t("edit") : t("deduct")}</h3>
        <form id="df" class="stack mt">
          <label>${t("date")}</label><input name="appliedAt" type="date" value="${esc(pre?.appliedAt || today())}">
          <label>${t("total")}</label><input name="amountAzn" type="number" step="0.01" required value="${esc(pre?.amountAzn || "")}">
          <label>${t("note")}</label><textarea name="note" required>${esc(pre?.note || "")}</textarea>
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      m.querySelector("#cx").onclick = () => { closeModal(); after?.cancel?.(); };
      m.querySelector("#df").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const body = JSON.stringify({
          employeeId: id, appliedAt: fd.get("appliedAt"), amountAzn: Money.parse(fd.get("amountAzn")), note: fd.get("note")
        });
        try {
          if (pre?.id) await api("/api/payroll/deductions/" + pre.id, { method: "PUT", body });
          else await api("/api/payroll/deduct", { method: "POST", body });
          closeModal(); toast("OK");
          if (after?.saved) await after.saved();
          else render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const hist = async (id) => {
      let h;
      try { h = await api(`/api/payroll/${id}/history?year=${state.payYear}&month=${state.payMonth}`); }
      catch (err) { toast(err.message, true); return; }
      const empName = h.employee.fullName;
      const reopen = { saved: async () => { await render(); await hist(id); }, cancel: () => hist(id) };
      const assignRows = h.assignments.length
        ? h.assignments.map(a => `<tr>
          <td>${a.mode === "Daily" ? t("daily") : t("monthly")}</td>
          <td class="money">${esc(a.assignedAzn)}</td>
          <td><button class="btn ghost tiny" data-as="${a.id}">${t("edit")}</button>
              <button class="btn danger tiny" data-adel="${a.id}">${t("delete")}</button></td>
        </tr>`).join("")
        : `<tr><td colspan="3" class="empty">${t("empty")}</td></tr>`;
      const remClass = Number(h.summary?.remainingAzn) > 0 ? "warn" : "ok";
      openModal(`<h3>${esc(empName)}</h3><p class="muted">${t("history")}</p>
        <div class="cards">
          <div class="card"><div class="k">${t("assigned")}</div><div class="v">${esc(h.summary?.assignedAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("cashPaid")}</div><div class="v ok">${esc(h.summary?.cashAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("advance")}</div><div class="v ok">${esc(h.summary?.advanceAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("productPaid")}</div><div class="v ok">${esc(h.summary?.inKindAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("remaining")}</div><div class="v ${remClass}">${esc(h.summary?.remainingAzn)} ₼</div></div>
        </div>
        <div class="row" style="justify-content:space-between;align-items:center">
          <h4>${t("salarySheet")}</h4>
          ${h.assignments.length ? "" : `<button class="btn tiny" id="newas">${t("assignSalary")}</button>`}
        </div>
        <table><thead><tr><th>${t("mode")}</th><th>${t("assigned")}</th><th></th></tr></thead>
        <tbody>${assignRows}</tbody></table>
        <h4>${t("paid")}</h4>
        <table><thead><tr>
          <th>${t("date")}</th><th>${t("kind")}</th><th>${t("cash")}</th><th>${t("advance")}</th>
          <th>${t("product")}</th><th>${t("inKind")}</th><th></th>
        </tr></thead>
        <tbody>${h.payments.map(p => `<tr>
          <td>${esc(p.paidAt)}</td>
          <td>${p.isAdvance ? `<span class="pill-adv">${t("advance")}</span>` : `<span class="pill-cash">${t("cash")}</span>`}</td>
          <td class="money">${p.isAdvance ? "—" : esc(p.cashAzn)}</td>
          <td class="money">${p.isAdvance ? esc(p.cashAzn) : "—"}</td>
          <td>${esc(p.productName)}${p.productName || Number(p.productQty) ? ` × ${esc(p.productQty)}` : "—"}</td>
          <td class="money">${esc(p.inKindAzn)}</td>
          <td><button class="btn ghost tiny" data-pe="${p.id}">${t("edit")}</button>
              <button class="btn danger tiny" data-pd="${p.id}">${t("delete")}</button></td>
        </tr>`).join("") || `<tr><td colspan="7" class="empty">${t("empty")}</td></tr>`}</tbody></table>
        <h4>${t("deductions")}</h4>
        <table><thead><tr><th>${t("date")}</th><th>${t("total")}</th><th>${t("note")}</th><th></th></tr></thead>
        <tbody>${h.deductions.map(d => `<tr><td>${esc(d.appliedAt)}</td><td>${esc(d.amountAzn)}</td><td>${esc(d.note)}</td>
          <td><button class="btn ghost tiny" data-de="${d.id}">${t("edit")}</button>
              <button class="btn danger tiny" data-dd="${d.id}">${t("delete")}</button></td></tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}</tbody></table>
        <div class="mt"><button class="btn ghost" id="cx">${t("close")}</button></div>`, true);
      modalRoot.querySelector("#cx").onclick = closeModal;
      modalRoot.querySelector("#newas")?.addEventListener("click", () =>
        assignModal({ employeeId: id, fullName: empName }, reopen));
      modalRoot.querySelectorAll("[data-as]").forEach(b => b.onclick = () => {
        const a = h.assignments.find(x => x.id == b.dataset.as);
        assignModal({ ...a, employeeId: id, fullName: empName }, reopen);
      });
      modalRoot.querySelectorAll("[data-adel]").forEach(b => b.onclick = async () => {
        if (!await confirmDialog(t("askDeleteSalary"))) return;
        try {
          await api("/api/payroll/assignments/" + b.dataset.adel, { method: "DELETE" });
          toast("OK");
          await reopen.saved();
        } catch (err) { toast(err.message, true); }
      });
      modalRoot.querySelectorAll("[data-pe]").forEach(b => b.onclick = () => {
        const p = h.payments.find(x => x.id == b.dataset.pe);
        payModal(id, p, reopen);
      });
      modalRoot.querySelectorAll("[data-pd]").forEach(b => b.onclick = async () => {
        if (!await confirmDialog(t("askDeletePay"))) return;
        try {
          await api("/api/payroll/payments/" + b.dataset.pd, { method: "DELETE" });
          toast("OK");
          await reopen.saved();
        } catch (err) { toast(err.message, true); }
      });
      modalRoot.querySelectorAll("[data-de]").forEach(b => b.onclick = () => {
        const d = h.deductions.find(x => x.id == b.dataset.de);
        dedModal(id, d, reopen);
      });
      modalRoot.querySelectorAll("[data-dd]").forEach(b => b.onclick = async () => {
        if (!await confirmDialog(t("askDeleteDeduct"))) return;
        try {
          await api("/api/payroll/deductions/" + b.dataset.dd, { method: "DELETE" });
          toast("OK");
          await reopen.saved();
        } catch (err) { toast(err.message, true); }
      });
    };
    root.querySelectorAll("[data-p]").forEach(b => b.onclick = () => payModal(Number(b.dataset.p)));
    root.querySelectorAll("[data-d]").forEach(b => b.onclick = () => dedModal(Number(b.dataset.d)));
    root.querySelectorAll("[data-h]").forEach(b => b.onclick = () => { hist(Number(b.dataset.h)).catch(err => toast(err.message, true)); });
  }

  async function pageStaff() {
    const data = await api("/api/staff");
    shell(`<div class="toolbar">
        <button class="btn" id="cs">${t("createStaff")}</button>
        <button class="btn ghost" id="wd">${t("withdraw")}</button>
      </div>
      <div class="cards"><div class="card"><div class="k">${t("staff")}</div><div class="v">${esc(data.totalAzn)} ₼</div></div></div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("itemName")}</th><th>${t("position")}</th>
      </tr></thead><tbody>
        ${data.people.map(p => `<tr><td>${esc(p.fullName)}</td><td>${esc(p.title)}</td></tr>`).join("") || `<tr><td colspan="2" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>
      <div class="card table-card mt"><table><thead><tr><th>${t("date")}</th><th>${t("staff")}</th><th>${t("total")}</th><th>${t("note")}</th><th></th></tr></thead>
      <tbody>${data.withdrawals.map(w => `<tr><td>${esc(w.takenAt)}</td><td>${esc(w.staff)}</td><td class="money">${esc(w.amountAzn)}</td><td>${esc(w.note)}</td>
        <td><button class="btn ghost tiny" data-we="${w.id}">${t("edit")}</button>
            <button class="btn danger tiny" data-wd="${w.id}">${t("delete")}</button></td></tr>`).join("") || `<tr><td colspan="5" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    root.querySelector("#cs").onclick = () => {
      const m = openModal(`<h3>${t("createStaff")}</h3><form id="sf" class="stack mt">
        <label>${t("name")}</label><input name="fullName" required>
        <label>${t("title")}</label><input name="title">
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#sf").onsubmit = async e => {
        e.preventDefault();
        const fd = Object.fromEntries(new FormData(e.target).entries());
        try { await api("/api/staff", { method: "POST", body: JSON.stringify(fd) }); closeModal(); render(); }
        catch (err) { toast(err.message, true); }
      };
    };
    const withdrawModal = (pre) => {
      const opts = data.people.map(p => `<option value="${p.id}" ${pre?.staffMemberId == p.id ? "selected" : ""}>${esc(p.fullName)}</option>`).join("");
      const m = openModal(`<h3>${pre?.id ? t("edit") : t("withdraw")}</h3><form id="wf" class="stack mt">
        <label>${t("staff")}</label><select name="staffMemberId">${opts}</select>
        <label>${t("total")}</label><input name="amountAzn" type="number" step="0.01" required value="${esc(pre?.amountAzn || "")}">
        <label>${t("note")}</label><textarea name="note" required>${esc(pre?.note || "")}</textarea>
        <label>${t("date")}</label><input name="takenAt" type="date" value="${esc(pre?.takenAt || today())}">
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#wf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const body = JSON.stringify({
          staffMemberId: Number(fd.get("staffMemberId")), amountAzn: Money.parse(fd.get("amountAzn")),
          note: fd.get("note"), takenAt: fd.get("takenAt")
        });
        try {
          if (pre?.id) await api("/api/staff/withdraw/" + pre.id, { method: "PUT", body });
          else await api("/api/staff/withdraw", { method: "POST", body });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#wd").onclick = () => withdrawModal();
    root.querySelectorAll("[data-we]").forEach(b => b.onclick = () =>
      withdrawModal(data.withdrawals.find(x => x.id == b.dataset.we)));
    root.querySelectorAll("[data-wd]").forEach(b => b.onclick = async () => {
      if (!await confirmDialog(t("askDeleteWithdraw"))) return;
      try {
        await api("/api/staff/withdraw/" + b.dataset.wd, { method: "DELETE" });
        toast("OK"); render();
      } catch (err) { toast(err.message, true); }
    });
  }

  async function pageExpenses() {
    const f = { category: "", from: "", to: "", q: "" };
    const qs = () => {
      const p = new URLSearchParams();
      if (f.category) p.set("category", f.category);
      if (f.from) p.set("from", f.from);
      if (f.to) p.set("to", f.to);
      if (f.q) p.set("q", f.q);
      const s = p.toString();
      return s ? "?" + s : "";
    };
    const readFilter = () => {
      f.category = root.querySelector("#ex-cat")?.value || "";
      f.from = root.querySelector("#ex-from")?.value || "";
      f.to = root.querySelector("#ex-to")?.value || "";
      f.q = (root.querySelector("#ex-q")?.value || "").trim();
    };
    const resultsHtml = (data) => `<div class="cards">
          <div class="card"><div class="k">${t("household")}</div><div class="v">${esc(data.totals.householdAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("business")}</div><div class="v">${esc(data.totals.businessAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("total")}</div><div class="v">${esc(data.totals.allAzn)} ₼</div></div>
        </div>
        <div class="card table-card"><table><thead><tr>
          <th>${t("date")}</th><th>${t("kind")}</th><th>${t("itemName")}</th><th>${t("qty")}</th><th>${t("unit")}</th><th>${t("total")}</th><th></th>
        </tr></thead><tbody>
        ${data.rows.map(r => `<tr>
          <td>${esc(r.spentAt)}</td><td>${r.category === "Business" ? t("business") : t("household")}</td>
          <td>${esc(r.name)}</td><td>${esc(r.quantity)}</td><td class="money">${esc(r.unitPriceAzn)}</td>
          <td class="money">${esc(r.totalAzn)}</td>
          <td><button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button></td>
        </tr>`).join("") || `<tr><td colspan="7" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>`;
    const bindRows = () => {
      root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
        await api("/api/expenses/" + b.dataset.del, { method: "DELETE" });
        await load();
      });
      attachTableMore(root.querySelector("#ex-results") || root);
    };
    let seq = 0;
    const load = async (keep) => {
      const n = ++seq;
      const data = await api("/api/expenses" + qs());
      if (n !== seq) return;
      const box = root.querySelector("#ex-results");
      if (keep && box) {
        box.innerHTML = resultsHtml(data);
        bindRows();
      } else paint(data);
    };
    const liveSearch = debounce(() => { readFilter(); load(true); }, 180);
    const paint = (data) => {
      shell(`<div class="toolbar">
          <button class="btn" id="addh">${t("household")}</button>
          <button class="btn biz" id="addb">${t("business")}</button>
        </div>
        <div class="toolbar filters">
          <div><label>${t("filter")}</label>
            <select id="ex-cat">
              <option value="">${t("all")}</option>
              <option value="Household" ${f.category === "Household" ? "selected" : ""}>${t("household")}</option>
              <option value="Business" ${f.category === "Business" ? "selected" : ""}>${t("business")}</option>
            </select>
          </div>
          <div><label>${t("fromDate")}</label><input id="ex-from" type="date" value="${esc(f.from)}"></div>
          <div><label>${t("toDate")}</label><input id="ex-to" type="date" value="${esc(f.to)}"></div>
          <div class="grow"><label>${t("search")}</label><input id="ex-q" value="${esc(f.q)}" placeholder="${esc(t("itemName"))}" autocomplete="off"></div>
          <button class="btn" id="ex-go">${t("apply")}</button>
          <button class="btn ghost" id="ex-reset" type="button">${t("reset")}</button>
        </div>
        <div id="ex-results">${resultsHtml(data)}</div>`);
      const openExp = (cat) => {
        const m = openModal(`<h3>${cat === "Business" ? t("business") : t("household")}</h3>
          <form id="xf" class="stack mt">
            <label>${t("itemName")}</label><input name="name" required>
            <div class="grid2">
              <div><label>${t("qty")}</label><input name="quantity" type="number" step="0.0001" value="1"></div>
              <div><label>${t("unit")}</label><input name="unitPriceAzn" type="number" step="0.01" value="0"></div>
            </div>
            <div class="live-total" id="lt">${t("total")}: 0.00 ₼</div>
            <label>${t("date")}</label><input name="spentAt" type="date" value="${today()}">
            <label>${t("note")}</label><input name="note">
            <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
          </form>`);
        const upd = () => m.querySelector("#lt").textContent = `${t("total")}: ${Money.fmt(Money.lineTotal(m.querySelector("[name=unitPriceAzn]").value, m.querySelector("[name=quantity]").value))}`;
        m.querySelectorAll("input").forEach(i => i.oninput = upd);
        m.querySelector("#cx").onclick = closeModal;
        m.querySelector("#xf").onsubmit = async e => {
          e.preventDefault();
          const fd = new FormData(e.target);
          try {
            await api("/api/expenses", { method: "POST", body: JSON.stringify({
              category: cat, name: fd.get("name"), quantity: Money.parse(fd.get("quantity")),
              unitPriceAzn: Money.parse(fd.get("unitPriceAzn")), spentAt: fd.get("spentAt"), note: fd.get("note")
            }) });
            closeModal(); await load();
          } catch (err) { toast(err.message, true); }
        };
      };
      root.querySelector("#addh").onclick = () => openExp("Household");
      root.querySelector("#addb").onclick = () => openExp("Business");
      const apply = async () => { readFilter(); await load(); };
      root.querySelector("#ex-go").onclick = apply;
      root.querySelector("#ex-cat").onchange = apply;
      root.querySelector("#ex-from").onchange = apply;
      root.querySelector("#ex-to").onchange = apply;
      root.querySelector("#ex-reset").onclick = async () => {
        f.category = ""; f.from = ""; f.to = ""; f.q = "";
        await load();
      };
      root.querySelector("#ex-q").oninput = liveSearch;
      root.querySelector("#ex-q").onkeydown = e => { if (e.key === "Enter") { e.preventDefault(); apply(); } };
      bindRows();
    };
    await load();
  }

  async function pageCustomers() {
    const f = { from: "", to: "", q: "", status: "" };
    const qs = () => {
      const p = new URLSearchParams();
      if (f.from) p.set("from", f.from);
      if (f.to) p.set("to", f.to);
      if (f.q) p.set("q", f.q);
      if (f.status) p.set("status", f.status);
      const s = p.toString();
      return s ? "?" + s : "";
    };
    const readFilter = () => {
      f.from = root.querySelector("#cu-from")?.value || "";
      f.to = root.querySelector("#cu-to")?.value || "";
      f.q = (root.querySelector("#cu-q")?.value || "").trim();
      f.status = root.querySelector("#cu-st")?.value || "";
    };
    let rows = [];
    const resultsHtml = (data) => {
      rows = data.rows || [];
      return `<div class="cards">
          <div class="card"><div class="k">${t("total")}</div><div class="v">${esc(data.totals.totalAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("remaining")}</div><div class="v warn">${esc(data.totals.remainingAzn)} ₼</div></div>
        </div>
        <div class="card table-card"><table><thead><tr>
          <th>${t("date")}</th><th>${t("customer")}</th><th>${t("phone")}</th><th>${t("email")}</th>
          <th>${t("fin")}</th><th>${t("serial")}</th><th>${t("productName")}</th><th>${t("total")}</th>
          <th>${t("official")}</th><th>${t("unofficial")}</th><th>${t("remaining")}</th><th>${t("due")}</th><th class="col-act"></th>
        </tr></thead><tbody>
        ${rows.map(r => `<tr class="clickable ${r.overdue ? "bad" : ""}" data-id="${r.id}">
          <td>${esc(r.dealDate)}</td><td>${esc(r.customerName)}</td><td>${esc(r.phone)}</td><td>${esc(r.email)}</td>
          <td>${esc(r.fin)}</td><td>${esc(r.serial)}</td><td>${esc(r.productName)}</td>
          <td class="money">${esc(r.totalAzn)}</td><td>${esc(r.officialPaidAzn)}</td><td>${esc(r.unofficialPaidAzn)}</td>
          <td class="money ${r.overdue ? "bad" : ""}">${esc(r.remainingAzn)}</td><td>${esc(r.dueDate)}</td>
          <td class="col-act">
            ${r.invoicePath ? `<a href="${esc(r.invoicePath)}" target="_blank">IMG</a> ` : ""}
            ${r.idCardPath ? `<a href="${esc(r.idCardPath)}" target="_blank">ID</a> ` : ""}
            <button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
            <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button>
          </td>
        </tr>`).join("") || `<tr><td colspan="13" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>`;
    };
    const bindRows = () => {
      root.querySelectorAll("tr[data-id]").forEach(tr => {
        tr.onclick = () => showDeal(rows.find(x => x.id == tr.dataset.id));
      });
      root.querySelectorAll(".col-act").forEach(td => td.onclick = e => e.stopPropagation());
      root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openDeal(rows.find(x => x.id == b.dataset.ed)));
      root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
        if (!await confirmDialog(t("askDeleteDeal"))) return;
        await api("/api/customers/" + b.dataset.del, { method: "DELETE" });
        await load();
      });
      attachTableMore(root.querySelector("#cu-results") || root);
    };
    let seq = 0;
    const load = async (keep) => {
      const n = ++seq;
      const data = await api("/api/customers" + qs());
      if (n !== seq) return;
      const box = root.querySelector("#cu-results");
      if (keep && box) {
        box.innerHTML = resultsHtml(data);
        bindRows();
      } else paint(data);
    };
    const liveSearch = debounce(() => { readFilter(); load(true); }, 180);
    const showDeal = (row) => {
      if (!row) return;
      const v = x => x ? esc(x) : t("none");
      const m = openModal(`<h3>${esc(row.customerName || t("customers"))}</h3>
        <div class="kv mt">
          <div><span>${t("date")}</span><b>${v(row.dealDate)}</b></div>
          <div><span>${t("due")}</span><b>${v(row.dueDate)}</b></div>
          <div><span>${t("customer")}</span><b>${v(row.customerName)}</b></div>
          <div><span>${t("phone")}</span><b>${v(row.phone)}</b></div>
          <div><span>${t("email")}</span><b>${v(row.email)}</b></div>
          <div><span>${t("fin")}</span><b>${v(row.fin)}</b></div>
          <div><span>${t("serial")}</span><b>${v(row.serial)}</b></div>
          <div><span>${t("productName")}</span><b>${v(row.productName)}</b></div>
          <div><span>${t("total")}</span><b>${v(row.totalAzn)} ₼</b></div>
          <div><span>${t("official")}</span><b>${v(row.officialPaidAzn)} ₼</b></div>
          <div><span>${t("unofficial")}</span><b>${v(row.unofficialPaidAzn)} ₼</b></div>
          <div><span>${t("goods")}</span><b>${v(row.goodsValueAzn)} ₼</b></div>
          <div><span>${t("remaining")}</span><b class="${row.overdue ? "bad" : "warn"}">${v(row.remainingAzn)} ₼</b></div>
        </div>
        ${(row.invoicePath || row.idCardPath) ? `<div class="deal-imgs">
          ${row.invoicePath ? `<div><span class="muted">${t("invoice")}</span><a href="${esc(row.invoicePath)}" target="_blank"><img class="deal-img" src="${esc(row.invoicePath)}" alt=""></a></div>` : ""}
          ${row.idCardPath ? `<div><span class="muted">${t("idCard")}</span><a href="${esc(row.idCardPath)}" target="_blank"><img class="deal-img" src="${esc(row.idCardPath)}" alt=""></a></div>` : ""}
        </div>` : ""}
        <div class="row mt">
          <button class="btn" id="ed">${t("edit")}</button>
          <button class="btn ghost" id="cx">${t("close")}</button>
        </div>`, true);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ed").onclick = () => { closeModal(); openDeal(row); };
    };
    const openDeal = (row) => {
        const m = openModal(`<h3>${row ? t("edit") : t("add")}</h3>
          <form id="cf" class="stack mt">
            <div class="grid2">
              <div><label>${t("date")}</label><input name="dealDate" type="date" value="${esc(row?.dealDate || today())}"></div>
              <div><label>${t("due")}</label><input name="dueDate" type="date" value="${esc(row?.dueDate || today())}"></div>
              <div><label>${t("customer")}</label><input name="customerName" required value="${esc(row?.customerName || "")}"></div>
              <div><label>${t("phone")}</label><input name="phone" value="${esc(row?.phone || "")}"></div>
              <div><label>${t("email")}</label><input name="email" type="email" value="${esc(row?.email || "")}"></div>
              <div><label>${t("fin")}</label><input name="fin" maxlength="7" value="${esc(row?.fin || "")}"></div>
              <div><label>${t("serial")}</label><input name="serial" value="${esc(row?.serial || "")}"></div>
              <div><label>${t("productName")}</label><input name="productName" value="${esc(row?.productName || "")}"></div>
              <div><label>${t("total")}</label><input name="totalAzn" type="number" step="0.01" value="${esc(row?.totalAzn || "0")}"></div>
              <div><label>${t("official")}</label><input name="officialPaidAzn" type="number" step="0.01" value="${esc(row?.officialPaidAzn || "0")}"></div>
              <div><label>${t("unofficial")}</label><input name="unofficialPaidAzn" type="number" step="0.01" value="${esc(row?.unofficialPaidAzn || "0")}"></div>
              <div><label>${t("goods")}</label><input name="goodsValueAzn" type="number" step="0.01" value="${esc(row?.goodsValueAzn || "0")}"></div>
            </div>
            <div class="live-total" id="lt">${t("remaining")}: 0.00 ₼</div>
            ${row?.invoicePath ? `<p class="muted"><a href="${esc(row.invoicePath)}" target="_blank">${t("currentInvoice")}</a></p>` : ""}
            <label>${t("invoice")}</label><input name="invoice" type="file" accept="image/*">
            ${row?.idCardPath ? `<p class="muted"><a href="${esc(row.idCardPath)}" target="_blank">${t("currentIdCard")}</a></p>` : ""}
            <label>${t("idCard")}</label><input name="idCard" type="file" accept="image/*">
            <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
          </form>`);
        const upd = () => {
          const q = Money.debt(m.querySelector("[name=totalAzn]").value, m.querySelector("[name=officialPaidAzn]").value, m.querySelector("[name=unofficialPaidAzn]").value);
          const el = m.querySelector("#lt");
          el.textContent = `${t("remaining")}: ${Money.fmt(q)}`;
          el.classList.toggle("warn", q > 0);
        };
        m.querySelectorAll("input").forEach(i => i.oninput = upd);
        upd();
        m.querySelector("#cx").onclick = closeModal;
        m.querySelector("#cf").onsubmit = async e => {
          e.preventDefault();
          try {
            const fd = new FormData(e.target);
            const saved = row
              ? await api("/api/customers/" + row.id, { method: "PUT", body: fd })
              : await api("/api/customers", { method: "POST", body: fd });
            closeModal();
            toast(t("remaining") + ": " + saved.remainingAzn + " ₼");
            await load();
          } catch (err) { toast(err.message, true); }
        };
    };
    const paint = (data) => {
      shell(`<div class="toolbar"><button class="btn" id="add">${t("add")}</button></div>
        <div class="toolbar filters">
          <div><label>${t("fromDate")}</label><input id="cu-from" type="date" value="${esc(f.from)}"></div>
          <div><label>${t("toDate")}</label><input id="cu-to" type="date" value="${esc(f.to)}"></div>
          <div><label>${t("filter")}</label>
            <select id="cu-st">
              <option value="">${t("all")}</option>
              <option value="remaining" ${f.status === "remaining" ? "selected" : ""}>${t("hasDebt")}</option>
              <option value="overdue" ${f.status === "overdue" ? "selected" : ""}>${t("overdue")}</option>
              <option value="paid" ${f.status === "paid" ? "selected" : ""}>${t("paid")}</option>
            </select>
          </div>
          <div class="grow"><label>${t("search")}</label><input id="cu-q" value="${esc(f.q)}" placeholder="${esc(t("customer") + " / " + t("phone") + " / " + t("fin"))}" autocomplete="off"></div>
          <button class="btn" id="cu-go">${t("apply")}</button>
          <button class="btn ghost" id="cu-reset" type="button">${t("reset")}</button>
        </div>
        <div id="cu-results">${resultsHtml(data)}</div>`);
      root.querySelector("#add").onclick = () => openDeal(null);
      const apply = async () => { readFilter(); await load(); };
      root.querySelector("#cu-go").onclick = apply;
      root.querySelector("#cu-st").onchange = apply;
      root.querySelector("#cu-from").onchange = apply;
      root.querySelector("#cu-to").onchange = apply;
      root.querySelector("#cu-reset").onclick = async () => {
        f.from = ""; f.to = ""; f.q = ""; f.status = "";
        await load();
      };
      root.querySelector("#cu-q").oninput = liveSearch;
      root.querySelector("#cu-q").onkeydown = e => { if (e.key === "Enter") { e.preventDefault(); apply(); } };
      bindRows();
    };
    await load();
  }

  async function pageParties() {
    const rows = await api("/api/parties");
    shell(`<div class="toolbar"><button class="btn" id="add">${t("createParty")}</button></div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("customer")}</th><th>${t("phone")}</th><th>${t("note")}</th><th class="col-act"></th>
      </tr></thead><tbody>
      ${rows.map(r => `<tr class="clickable" data-id="${r.id}">
        <td>${esc(r.name)}</td><td>${esc(r.phone)}</td><td>${esc(r.note)}</td>
        <td class="col-act">
          <button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
          <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button>
        </td>
      </tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>`);
    const openParty = (row) => {
      const m = openModal(`<h3>${row ? t("edit") : t("createParty")}</h3>
        <form id="pf" class="stack mt">
          <label>${t("customer")}</label><input name="name" required value="${esc(row?.name || "")}">
          <label>${t("phone")}</label><input name="phone" value="${esc(row?.phone || "")}">
          <label>${t("note")}</label><input name="note" value="${esc(row?.note || "")}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#pf").onsubmit = async e => {
        e.preventDefault();
        const fd = Object.fromEntries(new FormData(e.target).entries());
        try {
          if (row) await api("/api/parties/" + row.id, { method: "PUT", body: JSON.stringify(fd) });
          else await api("/api/parties", { method: "POST", body: JSON.stringify(fd) });
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const showParty = (r) => {
      if (!r) return;
      const v = x => x ? esc(x) : t("none");
      const m = openModal(`<h3>${esc(r.name)}</h3>
        <div class="kv mt">
          <div><span>${t("customer")}</span><b>${v(r.name)}</b></div>
          <div><span>${t("phone")}</span><b>${v(r.phone)}</b></div>
          <div><span>${t("note")}</span><b>${v(r.note)}</b></div>
        </div>
        <div class="row mt">
          <button class="btn" id="ed">${t("edit")}</button>
          <button class="btn danger" id="del">${t("delete")}</button>
          <button class="btn ghost" id="cx">${t("close")}</button>
        </div>`, true);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ed").onclick = () => { closeModal(); openParty(r); };
      m.querySelector("#del").onclick = async () => {
        if (!await confirmDialog(t("askDeleteParty"))) return;
        try { await api("/api/parties/" + r.id, { method: "DELETE" }); closeModal(); render(); }
        catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#add").onclick = () => openParty(null);
    root.querySelectorAll("tr[data-id]").forEach(tr => {
      tr.onclick = () => showParty(rows.find(x => x.id == tr.dataset.id));
    });
    root.querySelectorAll(".col-act").forEach(td => td.onclick = e => e.stopPropagation());
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openParty(rows.find(x => x.id == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
      if (!await confirmDialog(t("askDeleteParty"))) return;
      try { await api("/api/parties/" + b.dataset.del, { method: "DELETE" }); render(); }
      catch (err) { toast(err.message, true); }
    });
  }

  const BLEND_KINDS = ["Cubus", "Araq", "Konyak", "Caxir", "Spirt"];
  const LITERS_PER_TON = 1000;
  const drinkName = (kind) => t("drink" + kind);
  const qtyText = (v) => (v === null || v === undefined || v === "") ? t("none") : String(v);
  const optNum = (v) => {
    if (v === null || v === undefined || String(v).trim() === "") return null;
    const n = Money.parse(v);
    return Number.isFinite(n) ? n : null;
  };
  function bindLiterTon(modal) {
    const liter = modal.querySelector("[name=liter]");
    const ton = modal.querySelector("[name=ton]");
    if (!liter || !ton) return;
    liter.oninput = () => {
      if (liter.value === "") { ton.value = ""; return; }
      ton.value = (Money.parse(liter.value) / LITERS_PER_TON).toFixed(4).replace(/\.?0+$/, "");
    };
    ton.oninput = () => {
      if (ton.value === "") { liter.value = ""; return; }
      liter.value = (Money.parse(ton.value) * LITERS_PER_TON).toFixed(4).replace(/\.?0+$/, "");
    };
  }

  async function pageKupaj() {
    const data = await api("/api/blend");
    const s = data.spirit || {};
    const drinks = data.drinks || [];
    const history = data.history || [];
    const dayOf = (at) => String(at || "").slice(0, 10);
    const inRange = (at) => {
      const d = dayOf(at);
      if (state.kupajFrom && d < state.kupajFrom) return false;
      if (state.kupajTo && d > state.kupajTo) return false;
      return true;
    };
    const sumField = (rows, key) => rows.reduce((n, r) => n + (Number(r[key]) || 0), 0);
    const qtyPair = (liter, ton) => `${esc(liter)} ${t("liter")} / ${esc(ton)} ${t("ton")}`;
    const beforeOf = (r) => {
      if (r.beforeLiter != null && r.beforeTon != null) return { liter: r.beforeLiter, ton: r.beforeTon };
      const out = r.kind === "AraqUse" || r.kind === "Unexpected";
      const dLiter = out ? -Number(r.liter) : Number(r.liter);
      const dTon = out ? -Number(r.ton) : Number(r.ton);
      return { liter: Number(r.balanceLiter) - dLiter, ton: Number(r.balanceTon) - dTon };
    };
    const datedDrinks = drinks.filter(r => inRange(r.at));
    const datedHistory = history.filter(r => inRange(r.at));
    const viewDrinks = datedDrinks.filter(r => !state.kupajKind || r.kind === state.kupajKind);
    const viewHistory = datedHistory.filter(r => {
      if (!state.kupajKind) return true;
      if (state.kupajKind === "Araq") return r.kind === "AraqUse";
      if (state.kupajKind === "Spirt") return r.kind === "Receipt" || r.kind === "Adjust";
      return false;
    });
    const lostSpirit = datedHistory.filter(r => r.kind === "Unexpected");
    const araqIn = datedDrinks.filter(r => r.kind === "Araq");
    const araqLiter = sumField(araqIn, "liter");
    const araqTon = sumField(araqIn, "ton");
    const prodLiter = araqLiter / 2.5;
    const prodTon = araqTon / 2.5;
    const amount = viewDrinks.reduce((n, r) => n + (r.priceAzn ? Money.fromAzn(r.priceAzn) : 0), 0);
    const pct = Math.max(0, Math.min(100, Number(s.scalePercent) || 0));
    shell(`<div>
      <div class="cards">
        <div class="card"><div class="k">${t("spiritToProd")}</div><div class="v qty">${qtyPair(prodLiter, prodTon)}</div></div>
        <div class="card"><div class="k">${t("spiritUnexpected")}</div><div class="v qty">${qtyPair(sumField(lostSpirit, "liter"), sumField(lostSpirit, "ton"))}</div></div>
        <div class="card"><div class="k">${t("araqFromProd")}</div><div class="v qty">${qtyPair(araqLiter, araqTon)}</div></div>
        <div class="card"><div class="k">${t("amount")}</div><div class="v">${esc(Money.fmt(amount))}</div></div>
      </div>
      <div class="card">
        <div class="k">${t("spiritScale")} · ${esc(pct)}%</div>
        <div class="spirit-gauge"><span style="width:${pct}%"></span></div>
        <p class="muted">${t("spiritQty")}: ${esc(s.ton ?? 0)} ${t("ton")} / ${esc(s.liter ?? 0)} ${t("liter")}. ${t("araqYield")}: 2.5 × ${esc(s.ton ?? 0)} = ${esc(s.araqTon ?? 0)} ${t("ton")}</p>
      </div>
      <div class="toolbar filters">
        <div><label>${t("kind")}</label>
          <select id="kp-kind">
            <option value="">${t("all")}</option>
            ${BLEND_KINDS.map(k => `<option value="${k}" ${state.kupajKind === k ? "selected" : ""}>${esc(drinkName(k))}</option>`).join("")}
          </select>
        </div>
        <div><label>${t("fromDate")}</label><input id="kp-from" type="date" value="${esc(state.kupajFrom)}"></div>
        <div><label>${t("toDate")}</label><input id="kp-to" type="date" value="${esc(state.kupajTo)}"></div>
        <button class="btn" id="kp-go">${t("apply")}</button>
        <button class="btn ghost" type="button" id="kp-reset">${t("reset")}</button>
      </div>
      <div class="toolbar mt">
        <button class="btn plus" id="add-drink" title="${t("addDrink")}">+</button>
        <button class="btn" id="add-spirit">${t("addSpirit")}</button>
        <button class="btn ghost" id="unexp">${t("unexpected")}</button>
      </div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("kind")}</th><th>${t("liter")}</th><th>${t("ton")}</th><th>${t("price")}</th><th></th>
      </tr></thead><tbody>
      ${viewDrinks.map(r => `<tr>
        <td>${esc(r.at)}</td><td>${esc(drinkName(r.kind))}</td>
        <td>${esc(qtyText(r.liter))}</td><td>${esc(qtyText(r.ton))}</td>
        <td class="money">${r.priceAzn ? esc(r.priceAzn) : t("none")}</td>
        <td>
          <button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
          <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button>
        </td>
      </tr>`).join("") || `<tr><td colspan="6" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>
      <h3 class="mt">${t("spiritHistory")}</h3>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("kind")}</th>
        <th>${t("spiritBefore")}</th><th>${t("liter")}</th><th>${t("ton")}</th>
        <th>${t("remaining")}</th><th>${t("reason")}</th>
      </tr></thead><tbody>
      ${viewHistory.map(r => {
        const before = beforeOf(r);
        return `<tr>
        <td>${esc(r.at)}</td><td>${esc(t("blendMove" + r.kind))}</td>
        <td>${esc(before.ton)} ${t("ton")} / ${esc(before.liter)} ${t("liter")}</td>
        <td>${esc(r.liter)}</td><td>${esc(r.ton)}</td>
        <td>${esc(r.balanceTon)} ${t("ton")} / ${esc(r.balanceLiter)} ${t("liter")}</td>
        <td>${esc(r.reason || t("none"))}</td>
      </tr>`;
      }).join("") || `<tr><td colspan="7" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>
    </div>`);

    root.querySelector("#kp-go").onclick = () => {
      state.kupajKind = root.querySelector("#kp-kind").value;
      state.kupajFrom = root.querySelector("#kp-from").value;
      state.kupajTo = root.querySelector("#kp-to").value;
      render();
    };
    root.querySelector("#kp-reset").onclick = () => {
      state.kupajKind = "";
      state.kupajFrom = "";
      state.kupajTo = "";
      render();
    };

    const spiritModal = () => {
      const m = openModal(`<h3>${t("addSpirit")}</h3>
        <p class="muted">${t("literTonHint")}</p>
        <form id="sf" class="stack mt">
          <div class="grid2">
            <div><label>${t("liter")}</label><input name="liter" type="number" step="0.0001" value=""></div>
            <div><label>${t("ton")}</label><input name="ton" type="number" step="0.0001" value=""></div>
          </div>
          <label>${t("price")}</label><input name="priceAzn" type="number" step="0.01" value="${esc(s.priceAzn || "")}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      bindLiterTon(m);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#sf").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const body = { liter: optNum(fd.get("liter")), ton: optNum(fd.get("ton")), priceAzn: optNum(fd.get("priceAzn")) };
        try {
          await api("/api/blend/spirit", { method: "POST", body: JSON.stringify(body) });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };

    const drinkModal = (row) => {
      const kind = row?.kind || "Cubus";
      const m = openModal(`<h3>${row ? t("edit") : t("addDrink")}</h3>
        <form id="df" class="stack mt">
          <label>${t("kind")}</label>
          <select name="kind">${BLEND_KINDS.map(k => `<option value="${k}" ${k === kind ? "selected" : ""}>${esc(drinkName(k))}</option>`).join("")}</select>
          <p class="muted" id="araq-hint" style="display:${kind === "Araq" ? "" : "none"}">${t("araqSpiritHint")}</p>
          <p class="muted">${t("literTonHint")}</p>
          <div class="grid2">
            <div><label>${t("liter")}</label><input name="liter" type="number" step="0.0001" value="${row?.liter ?? ""}"></div>
            <div><label>${t("ton")}</label><input name="ton" type="number" step="0.0001" value="${row?.ton ?? ""}"></div>
          </div>
          <label>${t("price")}</label><input name="priceAzn" type="number" step="0.01" value="${row?.priceAzn ?? ""}">
          <label>${t("date")}</label><input name="at" type="date" value="${esc(row?.at || today())}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      bindLiterTon(m);
      m.querySelector("[name=kind]").onchange = () => {
        m.querySelector("#araq-hint").style.display = m.querySelector("[name=kind]").value === "Araq" ? "" : "none";
      };
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#df").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const body = {
          kind: fd.get("kind"),
          liter: optNum(fd.get("liter")),
          ton: optNum(fd.get("ton")),
          priceAzn: optNum(fd.get("priceAzn")),
          at: fd.get("at")
        };
        try {
          if (row) await api("/api/blend/drinks/" + row.id, { method: "PUT", body: JSON.stringify(body) });
          else await api("/api/blend/drinks", { method: "POST", body: JSON.stringify(body) });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };

    root.querySelector("#add-drink").onclick = () => drinkModal(null);
    root.querySelector("#add-spirit").onclick = () => spiritModal();
    root.querySelector("#unexp").onclick = () => {
      const m = openModal(`<h3>${t("unexpected")}</h3>
        <p class="muted">${t("literTonHint")}</p>
        <form id="uf" class="stack mt">
          <label>${t("reason")}</label><input name="reason" required>
          <div class="grid2">
            <div><label>${t("liter")}</label><input name="liter" type="number" step="0.0001"></div>
            <div><label>${t("ton")}</label><input name="ton" type="number" step="0.0001"></div>
          </div>
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      bindLiterTon(m);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#uf").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/blend/unexpected", { method: "POST", body: JSON.stringify({
            reason: fd.get("reason"), liter: optNum(fd.get("liter")), ton: optNum(fd.get("ton"))
          }) });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => drinkModal(viewDrinks.find(x => x.id == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
      if (!await confirmDialog(t("askDeleteDrink"))) return;
      try { await api("/api/blend/drinks/" + b.dataset.del, { method: "DELETE" }); render(); }
      catch (err) { toast(err.message, true); }
    });
  }

  async function pageWarehouse() {
    const [parties, stock] = await Promise.all([api("/api/parties"), api("/api/warehouse/stock")]);
    const aznStr = q => Money.toAzn(q).toFixed(2);
    const moneyOf = (s) => {
      const say = s.receivedQty || s.qty;
      const totalQ = Money.lineTotal(s.unitPriceAzn, say);
      const dmgQ = Money.lineTotal(s.unitPriceAzn, s.damageQty);
      return {
        totalAzn: s.totalAzn ?? aznStr(totalQ),
        damageAzn: s.damageAzn ?? aznStr(dmgQ),
        remainingAzn: s.remainingAzn ?? aznStr(totalQ - dmgQ)
      };
    };
    const isExciseBucket = state.whPartyId === "excise";
    const viewStock = !state.whPartyId
      ? []
      : stock.filter(s => isExciseBucket ? (!s.partyId || s.category === "Excise") : s.partyId == state.whPartyId);
    const ownerName = isExciseBucket
      ? t("Excise")
      : (parties.find(p => p.id == state.whPartyId)?.name || t("customer"));
    const customerRows = [
      ...parties.map(p => {
        const items = stock.filter(s => s.partyId == p.id);
        const qty = items.reduce((n, s) => n + Number(s.qty || 0), 0);
        return { id: p.id, name: p.name, phone: p.phone, count: items.length, qty };
      }),
      ...(stock.some(s => !s.partyId || s.category === "Excise")
        ? [{
            id: "excise",
            name: t("Excise"),
            phone: "",
            count: stock.filter(s => !s.partyId || s.category === "Excise").length,
            qty: stock.filter(s => !s.partyId || s.category === "Excise").reduce((n, s) => n + Number(s.qty || 0), 0)
          }]
        : [])
    ];
    if (!state.whPartyId) {
      shell(`<div>
        <div class="toolbar">
          <button class="btn ghost" id="go-parties">${t("createParty")}</button>
          <button class="btn" id="rc">${t("receipt")}</button>
        </div>
        <p class="muted">${t("customerGoods")}</p>
        <div class="card table-card"><table><thead><tr>
          <th>${t("customer")}</th><th>${t("phone")}</th><th>${t("itemCount")}</th><th>${t("remaining")}</th>
        </tr></thead><tbody>
        ${customerRows.map(r => `<tr class="clickable" data-party="${r.id}">
          <td>${esc(r.name)}</td><td>${esc(r.phone || t("none"))}</td>
          <td>${esc(r.count)}</td><td>${esc(r.qty)}</td>
        </tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>
      </div>`);
    } else {
    shell(`<div>
        <div class="toolbar">
          <button class="btn ghost" id="wh-back">${t("backToCustomers")}</button>
          <button class="btn ghost" id="go-parties">${t("createParty")}</button>
          <button class="btn" id="rc">${t("receipt")}</button>
        </div>
        <h3>${esc(ownerName)}</h3>
        <div class="card table-card"><table><thead><tr>
          <th>${t("kind")}</th><th>${t("owner")}</th><th>${t("itemName")}</th><th>${t("manufacturer")}</th>
          <th>${t("qty")}</th><th class="dmg">${t("damage")}</th><th class="dmg">${t("damagePct")}</th><th>${t("remaining")}</th>
          <th>${t("unit")}</th><th>${t("total")}</th><th class="dmg">${t("damageAzn")}</th><th>${t("remainAzn")}</th>
          <th>${t("minQty")}</th><th class="col-act"></th>
        </tr></thead><tbody>
        ${viewStock.map(s => {
          const mny = moneyOf(s);
          return `<tr class="clickable ${s.low ? "bad" : ""}" data-id="${s.id}">
          <td>${esc(t(s.category))}</td><td>${esc(s.owner)}</td>
          <td>${esc(s.name)}${s.boxName ? " / " + esc(s.boxName) : ""}</td>
          <td>${esc(s.manufacturer)}</td>
          <td>${esc(s.receivedQty || s.qty)}</td>
          <td class="dmg">${esc(s.damageQty ?? 0)}</td><td class="dmg">${esc(s.damagePercent ?? 0)}%</td>
          <td>${esc(s.qty)}</td>
          <td class="money">${esc(s.unitPriceAzn)}</td>
          <td class="money">${esc(mny.totalAzn)}</td>
          <td class="money dmg">${esc(mny.damageAzn)}</td>
          <td class="money">${esc(mny.remainingAzn)}</td>
          <td>${esc(s.minQty)}</td>
          <td class="col-act">
            <button class="btn ghost tiny" data-hist="${s.id}">${t("date")}</button>
            <button class="btn ghost tiny" data-ed="${s.id}">${t("edit")}</button>
            <button class="btn danger tiny" data-del="${s.id}">${t("delete")}</button>
          </td>
        </tr>`;
        }).join("") || `<tr><td colspan="14" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>
    </div>`);
    }
    const delStock = async (id) => {
      if (!await confirmDialog(t("askDeleteStock"))) return;
      try { await api("/api/warehouse/stock/" + id, { method: "DELETE" }); closeModal(); render(); }
      catch (err) { toast(err.message, true); }
    };
    const kindLabel = k => t("move" + k) === "move" + k ? k : t("move" + k);
    const showHistory = async (s) => {
      if (!s) return;
      let data;
      try { data = await api("/api/warehouse/stock/" + s.id + "/history"); }
      catch (err) { toast(err.message, true); return; }
      const rows = data.rows || [];
      const m = openModal(`<h3>${t("history")} — ${esc(s.name)}</h3>
        <p class="muted">${esc(s.owner || "")}</p>
        <div class="card table-card mt"><table><thead><tr>
          <th>${t("date")}</th><th>${t("kind")}</th><th>${t("qty")}</th>
          <th>${t("usedFor")}</th><th>${t("loanTo")}</th>
        </tr></thead><tbody>
        ${rows.map(r => `<tr>
          <td>${esc(r.at)}</td>
          <td>${esc(kindLabel(r.type))}</td>
          <td>${esc(r.qty)}</td>
          <td>${esc(r.reason || t("none"))}</td>
          <td>${esc(r.to || t("none"))}</td>
        </tr>`).join("") || `<tr><td colspan="5" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>
        <div class="row mt"><button class="btn ghost" id="cx">${t("close")}</button></div>`, true);
      m.querySelector("#cx").onclick = closeModal;
    };
    const openStock = (row) => {
      const m = openModal(`<h3>${row ? t("edit") : t("receipt")}</h3>
        <form id="rf" class="stack mt">
          <label>${t("kind")}</label>
          <select name="category">${CATS.map(c => {
            const sel = row?.category === c || (!row && state.whPartyId === "excise" && c === "Excise") || (!row && !state.whPartyId && c === "Box");
            return `<option value="${c}" ${sel ? "selected" : ""}>${t(c)}</option>`;
          }).join("")}</select>
          <div id="own">
            <label>${t("owner")}</label>
            <select name="partyId">${parties.map(p => `<option value="${p.id}" ${(row?.partyId || state.whPartyId) == p.id ? "selected" : ""}>${esc(p.name)}</option>`).join("")}</select>
          </div>
          <div class="grid2">
            <div><label>${t("manufacturer")}</label><input name="manufacturer" value="${esc(row?.manufacturer || "")}"></div>
            <div><label>${t("itemName")}</label><input name="name" required value="${esc(row?.name || "")}"></div>
            <div id="box-name"><label>${t("boxName")}</label><input name="boxName" value="${esc(row?.boxName || "")}"></div>
            <div id="box-inner"><label>${t("inner")}</label><input name="innerCount" type="number" step="0.0001" value="${esc(row?.innerCount ?? 0)}"></div>
            <div><label>${t("volume")}</label><input name="volume" value="${esc(row?.volume || "")}"></div>
            <div><label>${t("qty")}</label><input name="qty" type="number" step="0.0001" value="${esc(row ? (row.receivedQty || row.qty) : 10)}"></div>
            <div><label>${t("damage")}</label><input name="damageQty" type="number" step="0.0001" value="${esc(row?.damageQty ?? 0)}"></div>
            <div id="up"><label>${t("unit")}</label><input name="unitPriceAzn" type="number" step="0.01" value="${esc(row?.unitPriceAzn ?? 0)}"></div>
            <div><label>${t("minQty")}</label><input name="minQty" type="number" step="0.0001" value="${esc(row?.minQty ?? 0)}"></div>
          </div>
          <div class="live-total" id="lt">${t("damagePct")}: 0% · ${t("total")}: 0.00 ₼ · ${t("damageAzn")}: 0.00 ₼ · ${t("remainAzn")}: 0.00 ₼</div>
          <label>${t("date")}</label><input name="at" type="date" value="${esc(row?.lastAt || today())}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      const syncCat = () => {
        const cat = m.querySelector("[name=category]").value;
        m.querySelector("#own").style.display = cat === "Excise" ? "none" : "";
        m.querySelector("#box-name").style.display = cat === "Box" ? "" : "none";
        m.querySelector("#box-inner").style.display = cat === "Box" ? "" : "none";
        m.querySelector("#up").style.display = cat === "Excise" ? "none" : "";
      };
      const upd = () => {
        const q = m.querySelector("[name=qty]").value;
        const d = m.querySelector("[name=damageQty]").value;
        const unit = m.querySelector("[name=unitPriceAzn]").value;
        const sum = Money.lineTotal(unit, q);
        const dmg = Money.lineTotal(unit, d);
        m.querySelector("#lt").innerHTML =
          `<span class="dmg">${t("damagePct")}: ${esc(Money.damagePct(q, d))}%</span> · ${t("total")}: ${esc(Money.fmt(sum))} · <span class="dmg">${t("damageAzn")}: ${esc(Money.fmt(dmg))}</span> · ${t("remainAzn")}: ${esc(Money.fmt(sum - dmg))}`;
      };
      m.querySelector("[name=category]").onchange = () => { syncCat(); };
      m.querySelectorAll("input").forEach(i => i.oninput = upd);
      syncCat();
      upd();
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#rf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const cat = fd.get("category");
        const body = {
          partyId: cat === "Excise" ? null : (fd.get("partyId") ? Number(fd.get("partyId")) : null),
          category: cat, manufacturer: fd.get("manufacturer"), name: fd.get("name"),
          boxName: fd.get("boxName") || "", innerCount: Money.parse(fd.get("innerCount")),
          volume: fd.get("volume"), qty: Money.parse(fd.get("qty")), damageQty: Money.parse(fd.get("damageQty")),
          unitPriceAzn: Money.parse(fd.get("unitPriceAzn")), minQty: Money.parse(fd.get("minQty")), at: fd.get("at")
        };
        try {
          if (row) await api("/api/warehouse/stock/" + row.id, { method: "PUT", body: JSON.stringify(body) });
          else {
            const r = await api("/api/warehouse/receipt", { method: "POST", body: JSON.stringify(body) });
            toast(`${t("damagePct")}: ${r.damagePercent}%`);
          }
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const showStock = (s) => {
      if (!s) return;
      const v = x => (x !== null && x !== undefined && x !== "") ? esc(x) : t("none");
      const mny = moneyOf(s);
      const m = openModal(`<h3>${esc(s.name || t("warehouse"))}</h3>
        <div class="kv mt">
          <div><span>${t("kind")}</span><b>${v(t(s.category))}</b></div>
          <div><span>${t("owner")}</span><b>${v(s.owner)}</b></div>
          <div><span>${t("itemName")}</span><b>${v(s.name)}</b></div>
          <div><span>${t("manufacturer")}</span><b>${v(s.manufacturer)}</b></div>
          <div><span>${t("boxName")}</span><b>${v(s.boxName)}</b></div>
          <div><span>${t("inner")}</span><b>${v(s.innerCount)}</b></div>
          <div><span>${t("volume")}</span><b>${v(s.volume)}</b></div>
          <div><span>${t("qty")}</span><b>${v(s.receivedQty || s.qty)}</b></div>
          <div><span>${t("remaining")}</span><b>${v(s.qty)}</b></div>
          <div><span>${t("damage")}</span><b class="dmg">${v(s.damageQty ?? 0)}</b></div>
          <div><span>${t("damagePct")}</span><b class="dmg">${v(s.damagePercent ?? 0)}%</b></div>
          <div><span>${t("unit")}</span><b>${v(s.unitPriceAzn)} ₼</b></div>
          <div><span>${t("total")}</span><b>${v(mny.totalAzn)} ₼</b></div>
          <div><span>${t("damageAzn")}</span><b class="dmg">${v(mny.damageAzn)} ₼</b></div>
          <div><span>${t("remainAzn")}</span><b>${v(mny.remainingAzn)} ₼</b></div>
          <div><span>${t("minQty")}</span><b>${v(s.minQty)}</b></div>
          <div><span>${t("lastReceipt")}</span><b>${v(s.lastAt)}</b></div>
        </div>
        <div class="row mt">
          <button class="btn" id="hist">${t("date")}</button>
          <button class="btn" id="ed">${t("edit")}</button>
          <button class="btn danger" id="del">${t("delete")}</button>
          <button class="btn ghost" id="cx">${t("close")}</button>
        </div>`, true);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#hist").onclick = () => { closeModal(); showHistory(s); };
      m.querySelector("#ed").onclick = () => { closeModal(); openStock(s); };
      m.querySelector("#del").onclick = () => delStock(s.id);
    };
    if (!state.whPartyId) {
      root.querySelectorAll("tr[data-party]").forEach(tr => {
        tr.onclick = () => { state.whPartyId = tr.dataset.party; render(); };
      });
      root.querySelector("#go-parties").onclick = () => { state.page = "parties"; render(); };
      root.querySelector("#rc").onclick = () => openStock(null);
      return;
    }
    root.querySelector("#wh-back").onclick = () => { state.whPartyId = null; render(); };
    root.querySelectorAll("tr[data-id]").forEach(tr => {
      tr.onclick = () => showStock(viewStock.find(x => x.id == tr.dataset.id));
    });
    root.querySelectorAll(".col-act").forEach(td => td.onclick = e => e.stopPropagation());
    root.querySelectorAll("[data-hist]").forEach(b => b.onclick = () => showHistory(viewStock.find(x => x.id == b.dataset.hist)));
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openStock(viewStock.find(x => x.id == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = () => delStock(b.dataset.del));
    root.querySelector("#go-parties").onclick = () => { state.page = "parties"; render(); };
    root.querySelector("#rc").onclick = () => openStock(null);
  }

  async function pageProduction() {
    const [parties, stock, orders, loans, debts] = await Promise.all([
      api("/api/parties"), api("/api/warehouse/stock"), api("/api/production"), api("/api/warehouse/loans"),
      api("/api/warehouse/factory-debt")
    ]);
    const stockOpts = (sel, fromDebt) => (fromDebt ? debts : stock).map(s => {
      const id = fromDebt ? s.stockId : s.id;
      const qty = s.qty;
      return `<option value="${id}" ${sel == id ? "selected" : ""}>${esc(s.owner)} — ${esc(s.name)} (${qty})</option>`;
    }).join("") || `<option value="">${t("empty")}</option>`;
    shell(`<div class="toolbar"><button class="btn" id="pr">${t("produce")}</button></div>
      <h3>${t("loans")}</h3>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("borrower")}</th><th>${t("lender")}</th><th>${t("itemName")}</th><th>${t("qty")}</th>
      </tr></thead><tbody>
      ${loans.map(l => `<tr><td>${esc(l.at)}</td><td>${esc(l.borrower)}</td><td>${esc(l.lender)}</td>
        <td>${esc(l.materialName)}</td><td>${esc(l.qty)}</td></tr>`).join("") || `<tr><td colspan="5" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>
      <h3 class="mt">${t("production")}</h3>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("customer")}</th><th>${t("productName")}</th><th>${t("status")}</th><th>${t("output")}</th><th class="col-act"></th>
      </tr></thead>
      <tbody>${orders.map(o => `<tr class="clickable" data-id="${o.id}">
        <td>${esc(o.at)}</td><td>${esc(o.customer)}</td><td>${esc(o.productName)}</td>
        <td>${o.isCompleted ? t("accepted") : t("inProduction")}</td>
        <td>${o.isCompleted ? esc(o.outputQty) : t("none")}</td>
        <td class="col-act">
          ${o.isCompleted ? "" : `<button class="btn ghost tiny" data-ed="${o.id}">${t("edit")}</button>
          <button class="btn danger tiny" data-del="${o.id}">${t("stopProduction")}</button>`}
        </td>
      </tr>`).join("") || `<tr><td colspan="6" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    const openProd = async (row) => {
      let detail = null;
      if (row) {
        try { detail = await api("/api/production/" + row.id); }
        catch (err) { toast(err.message, true); return; }
        if (detail.isCompleted) { toast(t("accepted"), true); return; }
      }
      const mats = detail?.materials?.length ? detail.materials : [{ stockId: "", qty: 1 }];
      const m = openModal(`<h3>${row ? t("edit") : t("produce")}</h3>
        <form id="prf" class="stack mt">
          <label>${t("customer")}</label>
          <select name="partyId">${parties.map(p => `<option value="${p.id}" ${detail && detail.partyId == p.id ? "selected" : ""}>${esc(p.name)}</option>`).join("")}</select>
          <div><label>${t("productName")}</label><input name="productName" value="${esc(detail?.productName || "Araq")}" required></div>
          <label>${t("materials")}</label>
          <div id="lines"></div>
          <button type="button" class="btn ghost tiny" id="addm">+ ${t("materials")}</button>
          <label>${t("date")}</label><input name="at" type="date" value="${esc(detail?.at || today())}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`, true);
      const addLine = (line) => {
        const fromDebt = !!line?.fromFactoryDebt;
        const wrap = document.createElement("div");
        wrap.className = "mat-line mt";
        wrap.innerHTML = `<select name="source">
            <option value="wh" ${fromDebt ? "" : "selected"}>${t("fromWarehouse")}</option>
            <option value="debt" ${fromDebt ? "selected" : ""}>${t("useFactoryDebt")}</option>
          </select>
          <select name="stockId">${stockOpts(line?.stockId, fromDebt)}</select>
          <input name="qty" type="number" step="0.0001" value="${esc(line?.qty ?? 1)}" placeholder="${t("qty")}">
          <button type="button" class="btn danger icon rm" title="${t("removeLine")}">×</button>`;
        wrap.querySelector("[name=source]").onchange = e => {
          wrap.querySelector("[name=stockId]").innerHTML = stockOpts("", e.target.value === "debt");
        };
        wrap.querySelector(".rm").onclick = () => wrap.remove();
        m.querySelector("#lines").appendChild(wrap);
      };
      mats.forEach(addLine);
      m.querySelector("#addm").onclick = () => addLine({});
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#prf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const sources = fd.getAll("source");
        const stockIds = fd.getAll("stockId");
        const qtys = fd.getAll("qty");
        const materials = stockIds.map((id, i) => ({
          stockId: Number(id), qty: Money.parse(qtys[i]), fromFactoryDebt: sources[i] === "debt"
        })).filter(x => x.stockId > 0);
        if (!materials.length) { toast(t("materials"), true); return; }
        const body = {
          partyId: Number(fd.get("partyId")), productName: fd.get("productName"),
          at: fd.get("at"),
          materials
        };
        try {
          const r = row
            ? await api("/api/production/" + row.id, { method: "PUT", body: JSON.stringify(body) })
            : await api("/api/production", { method: "POST", body: JSON.stringify(body) });
          closeModal();
          toast(r.loans?.length ? `${t("loans")}: ${r.loans.map(x => x.qty + " " + x.materialName).join(", ")}` : "OK");
          render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const showProd = async (row) => {
      if (!row) return;
      let detail;
      try { detail = await api("/api/production/" + row.id); }
      catch (err) { toast(err.message, true); return; }
      const mats = detail.materials || [];
      const m = openModal(`<h3>${esc(detail.productName)}</h3>
        <div class="kv mt">
          <div><span>${t("customer")}</span><b>${esc(detail.customer)}</b></div>
          <div><span>${t("date")}</span><b>${esc(detail.at)}</b></div>
          <div><span>${t("status")}</span><b>${detail.isCompleted ? t("accepted") : t("inProduction")}</b></div>
          <div><span>${t("output")}</span><b>${detail.isCompleted ? esc(detail.outputQty) : t("none")}</b></div>
        </div>
        <h3 class="mt">${t("sentMaterials")}</h3>
        <div class="card table-card mt"><table><thead><tr>
          <th>${t("itemName")}</th><th>${t("owner")}</th><th>${t("sentQty")}</th>
          ${detail.isCompleted ? `<th>${t("usedQty")}</th><th>${t("leftover")}</th>` : ""}
        </tr></thead><tbody>
        ${mats.map(x => `<tr>
          <td>${esc(x.name)}${x.fromFactoryDebt ? ` · ${t("fromDebt")}` : ""}</td><td>${esc(x.owner)}</td><td>${esc(x.qty)}</td>
          ${detail.isCompleted ? `<td>${esc(x.usedQty ?? x.qty)}</td><td>${esc(x.leftoverQty ?? 0)}</td>` : ""}
        </tr>`).join("") || `<tr><td colspan="${detail.isCompleted ? 5 : 3}" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>
        <div class="row mt">
          ${detail.isCompleted ? "" : `<button class="btn" id="ed">${t("edit")}</button>
          <button class="btn danger" id="stop">${t("stopProduction")}</button>`}
          <button class="btn ghost" id="cx">${t("close")}</button>
        </div>`, true);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ed")?.addEventListener("click", () => { closeModal(); openProd(row); });
      m.querySelector("#stop")?.addEventListener("click", async () => {
        if (!await confirmDialog(t("askStopProduction"))) return;
        try { await api("/api/production/" + row.id, { method: "DELETE" }); closeModal(); render(); }
        catch (err) { toast(err.message, true); }
      });
    };
    const stopProd = async (id) => {
      if (!await confirmDialog(t("askStopProduction"))) return;
      try { await api("/api/production/" + id, { method: "DELETE" }); render(); }
      catch (err) { toast(err.message, true); }
    };
    root.querySelector("#pr").onclick = () => openProd(null);
    root.querySelectorAll("tr[data-id]").forEach(tr => {
      tr.onclick = () => showProd(orders.find(x => x.id == tr.dataset.id));
    });
    root.querySelectorAll(".col-act").forEach(td => td.onclick = e => e.stopPropagation());
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openProd(orders.find(x => x.id == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = () => stopProd(b.dataset.del));
  }

  async function pageFinished() {
    const [parties, rows, openOrders] = await Promise.all([
      api("/api/parties"), api("/api/finished"), api("/api/production?open=true")
    ]);
    const viewRows = state.finPartyId ? rows.filter(r => r.partyId == state.finPartyId) : [];
    const ownerName = parties.find(p => p.id == state.finPartyId)?.name || t("customer");
    if (!state.finPartyId) {
      shell(`<div class="toolbar"><button class="btn" id="add">${t("receiveFinished")}</button></div>
        ${openOrders.length ? "" : `<p class="muted">${t("noOpenProductionHint")}</p>`}
        <p class="muted">${t("customerProducts")}</p>
        <div class="card table-card"><table><thead><tr>
          <th>${t("customer")}</th><th>${t("itemCount")}</th><th>${t("qty")}</th>
        </tr></thead>
        <tbody>${parties.map(p => {
          const items = rows.filter(r => r.partyId == p.id);
          const qty = items.reduce((n, r) => n + Number(r.qty || 0), 0);
          return `<tr class="clickable" data-party="${p.id}">
            <td>${esc(p.name)}</td><td>${esc(items.length)}</td><td>${esc(qty)}</td>
          </tr>`;
        }).join("") || `<tr><td colspan="3" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    } else {
      shell(`<div class="toolbar">
          <button class="btn ghost" id="fin-back">${t("backToCustomers")}</button>
          <button class="btn" id="add">${t("receiveFinished")}</button>
        </div>
        ${openOrders.length ? "" : `<p class="muted">${t("noOpenProductionHint")}</p>`}
        <h3>${esc(ownerName)}</h3>
        <div class="card table-card"><table><thead><tr>
          <th>${t("owner")}</th><th>${t("itemName")}</th><th>${t("qty")}</th><th class="col-act"></th>
        </tr></thead>
        <tbody>${viewRows.map(r => `<tr>
          <td>${esc(r.owner)}</td><td>${esc(r.name)}</td><td>${esc(r.qty)}</td>
          <td class="col-act">
            <button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
            <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button>
          </td>
        </tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    }
    const openFin = async (row) => {
      if (row) {
        const m = openModal(`<h3>${t("edit")}</h3><form id="ff" class="stack mt">
          <label>${t("customer")}</label>
          <select name="partyId">${parties.map(p => `<option value="${p.id}" ${row.partyId == p.id ? "selected" : ""}>${esc(p.name)}</option>`).join("")}</select>
          <label>${t("itemName")}</label><input name="name" value="${esc(row.name || "")}" required>
          <label>${t("qty")}</label><input name="qty" type="number" step="0.0001" value="${esc(row.qty ?? "")}" required>
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
        m.querySelector("#cx").onclick = closeModal;
        m.querySelector("#ff").onsubmit = async e => {
          e.preventDefault();
          const fd = new FormData(e.target);
          try {
            await api("/api/finished/" + row.id, { method: "PUT", body: JSON.stringify({
              partyId: Number(fd.get("partyId")), name: fd.get("name"), qty: Money.parse(fd.get("qty"))
            }) });
            closeModal(); render();
          } catch (err) { toast(err.message, true); }
        };
        return;
      }
      if (!openOrders.length) {
        const m = openModal(`<h3>${t("receiveFinished")}</h3>
          <p class="mt">${t("noOpenProductionHint")}</p>
          <div class="row mt"><button class="btn" id="go-prod">${t("goToProduction")}</button>${cancelBtn()}</div>`);
        m.querySelector("#cx").onclick = closeModal;
        m.querySelector("#go-prod").onclick = () => {
          closeModal();
          state.page = "production";
          state.navGroup = groupFor(state.page);
          render();
        };
        return;
      }
      const m = openModal(`<h3>${t("receiveFinished")}</h3><form id="ff" class="stack mt">
        <p class="muted">${t("receiveHint")}</p>
        <label>${t("selectProduction")}</label>
        <select name="productionOrderId" id="poid">${openOrders.map(o =>
          `<option value="${o.id}">${esc(o.at)} — ${esc(o.customer)} — ${esc(o.productName)}</option>`).join("")}</select>
        <div class="kv" id="pinfo"></div>
        <label>${t("output")}</label><input name="qty" type="number" step="0.0001" required>
        <label>${t("usedQty")}</label>
        <div id="ulines"></div>
        <label>${t("date")}</label><input name="at" type="date" value="${today()}">
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`, true);
      const fillUsage = async (id) => {
        const detail = await api("/api/production/" + id);
        m.querySelector("#pinfo").innerHTML = `
          <div><span>${t("customer")}</span><b>${esc(detail.customer)}</b></div>
          <div><span>${t("productName")}</span><b>${esc(detail.productName)}</b></div>`;
        m.querySelector("#ulines").innerHTML = (detail.materials || []).map(x => `
          <div class="grid2 mt">
            <div>
              <label>${esc(x.owner)} — ${esc(x.name)}</label>
              <input value="${t("sentQty")}: ${esc(x.qty)}" disabled>
            </div>
            <div>
              <label>${t("usedQty")}</label>
              <input name="usedQty" data-move="${x.moveId}" data-sent="${x.qty}" type="number" step="0.0001" min="0" max="${x.qty}" value="${esc(x.qty)}" required>
            </div>
          </div>`).join("") || `<p class="muted">${t("empty")}</p>`;
      };
      try { await fillUsage(openOrders[0].id); }
      catch (err) { toast(err.message, true); closeModal(); return; }
      m.querySelector("#poid").onchange = async e => {
        try { await fillUsage(e.target.value); }
        catch (err) { toast(err.message, true); }
      };
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ff").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const materials = [...m.querySelectorAll("[data-move]")].map(inp => ({
          moveId: Number(inp.dataset.move), usedQty: Money.parse(inp.value)
        }));
        try {
          await api("/api/finished", { method: "POST", body: JSON.stringify({
            productionOrderId: Number(fd.get("productionOrderId")),
            qty: Money.parse(fd.get("qty")),
            at: fd.get("at"),
            materials
          }) });
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#add").onclick = () => openFin(null).catch(err => toast(err.message, true));
    if (!state.finPartyId) {
      root.querySelectorAll("tr[data-party]").forEach(tr => {
        tr.onclick = () => { state.finPartyId = tr.dataset.party; render(); };
      });
      return;
    }
    root.querySelector("#fin-back").onclick = () => { state.finPartyId = null; render(); };
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openFin(viewRows.find(x => x.id == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
      if (!await confirmDialog(t("askDeleteFinished"))) return;
      try { await api("/api/finished/" + b.dataset.del, { method: "DELETE" }); render(); }
      catch (err) { toast(err.message, true); }
    });
  }

  async function pagePayables() {
    if (!state.payablesYear) {
      const now = new Date();
      state.payablesYear = now.getFullYear();
      state.payablesMonth = now.getMonth() + 1;
    }
    const data = await api(`/api/payables?year=${state.payablesYear}&month=${state.payablesMonth}`);
    const rows = data.rows || [];
    shell(`<div class="toolbar">
        <button class="btn" id="add">${t("addPayable")}</button>
        <label>${t("year")}</label>
        <input id="pb-year" type="number" min="2000" max="2100" value="${state.payablesYear}">
        <label>${t("month")}</label>
        <select id="pb-month">${[1,2,3,4,5,6,7,8,9,10,11,12].map(n =>
          `<option value="${n}" ${state.payablesMonth === n ? "selected" : ""}>${t("m" + n)}</option>`).join("")}</select>
        <button class="btn ghost" id="pb-apply">${t("apply")}</button>
      </div>
      <p class="muted">${t("payableHint")}</p>
      <div class="cards">
        <div class="card"><div class="k">${t("total")}</div><div class="v">${esc(data.totals?.totalAzn || "0.00")} ₼</div></div>
        <div class="card"><div class="k">${t("cashHand")}</div><div class="v ok">${esc(data.totals?.cashAzn || "0.00")} ₼</div></div>
        <div class="card"><div class="k">${t("bankPay")}</div><div class="v ok">${esc(data.totals?.bankAzn || "0.00")} ₼</div></div>
        <div class="card"><div class="k">${t("remaining")}</div><div class="v ${Number(data.totals?.remainingAzn) > 0 ? "warn" : "ok"}">${esc(data.totals?.remainingAzn || "0.00")} ₼</div></div>
      </div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("supplier")}</th><th>${t("kind")}</th><th>${t("itemName")}</th>
        <th>${t("qty")}</th><th>${t("unit")}</th><th>${t("total")}</th>
        <th>${t("cashHand")}</th><th>${t("bankPay")}</th><th>${t("remaining")}</th><th></th><th class="col-act"></th>
      </tr></thead>
      <tbody>${rows.map(r => `<tr class="clickable" data-id="${r.id}">
        <td>${esc(r.paidAt)}</td><td>${esc(r.supplierName)}</td><td>${esc(t(r.category))}</td>
        <td>${esc(r.productName)}</td><td>${esc(r.qty)}</td>
        <td class="money">${esc(r.unitPriceAzn)}</td><td class="money">${esc(r.totalAzn)}</td>
        <td class="money">${esc(r.cashAzn)}</td><td class="money">${esc(r.bankAzn)}</td>
        <td class="money ${Number(r.remainingAzn) > 0 ? "warn" : "ok"}">${esc(r.remainingAzn)}</td>
        <td>${r.receiptPath ? `<a href="${esc(r.receiptPath)}" target="_blank">IMG</a>` : t("none")}</td>
        <td class="col-act">
          <button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
          <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button>
        </td>
      </tr>`).join("") || `<tr><td colspan="12" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    root.querySelector("#pb-apply").onclick = () => {
      state.payablesYear = Number(root.querySelector("#pb-year").value) || state.payablesYear;
      state.payablesMonth = Number(root.querySelector("#pb-month").value) || state.payablesMonth;
      render();
    };
    const openPay = (row) => {
      const m = openModal(`<h3>${row ? t("edit") : t("addPayable")}</h3>
        <form id="pbf" class="stack mt">
          <div class="grid2">
            <div><label>${t("date")}</label><input name="paidAt" type="date" required value="${esc(row?.paidAt || today())}"></div>
            <div><label>${t("supplier")}</label><input name="supplierName" required value="${esc(row?.supplierName || "")}"></div>
            <div><label>${t("kind")}</label>
              <select name="category">${CATS.map(c => `<option value="${c}" ${row?.category === c ? "selected" : ""}>${t(c)}</option>`).join("")}</select>
            </div>
            <div><label>${t("itemName")}</label><input name="productName" required value="${esc(row?.productName || "")}"></div>
            <div><label>${t("qty")}</label><input name="qty" type="number" step="0.0001" required value="${esc(row?.qty ?? 1)}"></div>
            <div><label>${t("unit")}</label><input name="unitPriceAzn" type="number" step="0.01" value="${esc(row?.unitPriceAzn || "0")}"></div>
            <div><label>${t("cashHand")}</label><input name="cashAzn" type="number" step="0.01" value="${esc(row?.cashAzn || "0")}"></div>
            <div><label>${t("bankPay")}</label><input name="bankAzn" type="number" step="0.01" value="${esc(row?.bankAzn || "0")}"></div>
          </div>
          <div class="live-total" id="lt">${t("total")}: 0.00 ₼ · ${t("remaining")}: 0.00 ₼</div>
          ${row?.receiptPath ? `<p class="muted"><a href="${esc(row.receiptPath)}" target="_blank">${t("currentReceipt")}</a></p>` : ""}
          <label>${t("receiptPhoto")}</label><input name="receipt" type="file" accept="image/*">
          <label>${t("note")}</label><input name="note" value="${esc(row?.note || "")}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      const upd = () => {
        const total = Money.lineTotal(m.querySelector("[name=unitPriceAzn]").value, m.querySelector("[name=qty]").value);
        const paid = Money.fromAzn(m.querySelector("[name=cashAzn]").value) + Money.fromAzn(m.querySelector("[name=bankAzn]").value);
        const left = total - paid;
        const el = m.querySelector("#lt");
        el.textContent = `${t("total")}: ${Money.fmt(total)} · ${t("paid")}: ${Money.fmt(paid)} · ${t("remaining")}: ${Money.fmt(left)}`;
        el.classList.toggle("warn", left > 0);
      };
      m.querySelectorAll("input").forEach(i => i.oninput = upd);
      upd();
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#pbf").onsubmit = async e => {
        e.preventDefault();
        try {
          const fd = new FormData(e.target);
          const saved = row
            ? await api("/api/payables/" + row.id, { method: "PUT", body: fd })
            : await api("/api/payables", { method: "POST", body: fd });
          closeModal();
          toast(`${t("remaining")}: ${saved.remainingAzn} ₼`);
          const d = new Date(saved.paidAt);
          if (!Number.isNaN(d.getTime())) {
            state.payablesYear = d.getFullYear();
            state.payablesMonth = d.getMonth() + 1;
          }
          render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const showPay = (r) => {
      if (!r) return;
      const v = x => (x !== null && x !== undefined && x !== "") ? esc(x) : t("none");
      const m = openModal(`<h3>${esc(r.productName || t("payables"))}</h3>
        <div class="kv mt">
          <div><span>${t("date")}</span><b>${v(r.paidAt)}</b></div>
          <div><span>${t("supplier")}</span><b>${v(r.supplierName)}</b></div>
          <div><span>${t("kind")}</span><b>${v(t(r.category))}</b></div>
          <div><span>${t("itemName")}</span><b>${v(r.productName)}</b></div>
          <div><span>${t("qty")}</span><b>${v(r.qty)}</b></div>
          <div><span>${t("unit")}</span><b>${v(r.unitPriceAzn)} ₼</b></div>
          <div><span>${t("total")}</span><b>${v(r.totalAzn)} ₼</b></div>
          <div><span>${t("cashHand")}</span><b>${v(r.cashAzn)} ₼</b></div>
          <div><span>${t("bankPay")}</span><b>${v(r.bankAzn)} ₼</b></div>
          <div><span>${t("remaining")}</span><b>${v(r.remainingAzn)} ₼</b></div>
          <div><span>${t("note")}</span><b>${v(r.note)}</b></div>
        </div>
        ${r.receiptPath ? `<div class="deal-imgs mt"><div><span class="muted">${t("receiptPhoto")}</span><a href="${esc(r.receiptPath)}" target="_blank"><img class="deal-img" src="${esc(r.receiptPath)}" alt=""></a></div></div>` : ""}
        <div class="row mt">
          <button class="btn" id="ed">${t("edit")}</button>
          <button class="btn danger" id="del">${t("delete")}</button>
          <button class="btn ghost" id="cx">${t("close")}</button>
        </div>`, true);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ed").onclick = () => { closeModal(); openPay(r); };
      m.querySelector("#del").onclick = async () => {
        if (!await confirmDialog(t("askDeletePayable"))) return;
        try { await api("/api/payables/" + r.id, { method: "DELETE" }); closeModal(); render(); }
        catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#add").onclick = () => openPay(null);
    root.querySelectorAll("tr[data-id]").forEach(tr => {
      tr.onclick = () => showPay(rows.find(x => x.id == tr.dataset.id));
    });
    root.querySelectorAll(".col-act").forEach(td => td.onclick = e => e.stopPropagation());
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openPay(rows.find(x => x.id == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
      if (!await confirmDialog(t("askDeletePayable"))) return;
      try { await api("/api/payables/" + b.dataset.del, { method: "DELETE" }); render(); }
      catch (err) { toast(err.message, true); }
    });
  }

  async function pageReturns() {
    const rows = await api("/api/returns");
    shell(`<h3>${t("returnsHistory")}</h3>
      <div class="card table-card mt"><table><thead><tr>
        <th>${t("date")}</th><th>${t("customer")}</th><th>${t("productName")}</th>
        <th>${t("itemName")}</th><th>${t("owner")}</th>
        <th>${t("sentQty")}</th><th>${t("usedQty")}</th><th>${t("leftover")}</th>
      </tr></thead>
      <tbody>${rows.map(r => `<tr>
        <td>${esc(r.at)}</td><td>${esc(r.customer || r.owner || "")}</td><td>${esc(r.productName || "")}</td>
        <td>${esc(r.name)}</td><td>${esc(r.owner)}</td>
        <td>${r.sentQty == null ? t("none") : esc(r.sentQty)}</td>
        <td>${r.usedQty == null ? t("none") : esc(r.usedQty)}</td>
        <td>${esc(r.leftoverQty ?? r.qty)}</td>
      </tr>`).join("") || `<tr><td colspan="8" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
  }

  async function pageFactoryDebt() {
    const [rows, stock] = await Promise.all([api("/api/warehouse/factory-debt"), api("/api/warehouse/stock")]);
    shell(`<div class="toolbar"><button class="btn" id="add">${t("addDebt")}</button></div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("itemName")}</th><th></th><th>${t("owner")}</th><th>${t("qty")}</th><th>${t("issuedAt")}</th><th class="col-act"></th>
      </tr></thead><tbody>
      ${rows.map(r => `<tr>
        <td>${esc(r.name)}</td><td>${esc(t(r.category))}</td><td>${esc(r.owner)}</td>
        <td>${esc(r.qty)}</td><td>${esc(r.issuedAt)}</td>
        <td class="col-act">
          <button class="btn ghost tiny" data-ed="${r.stockId}">${t("edit")}</button>
          <button class="btn danger tiny" data-del="${r.stockId}">${t("delete")}</button>
        </td>
      </tr>`).join("") || `<tr><td colspan="6" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>`);
    const openDebt = (row) => {
      const m = openModal(`<h3>${row ? t("edit") : t("addDebt")}</h3><form id="df" class="stack mt">
        ${row
          ? `<p class="muted">${esc(row.owner)} — ${esc(row.name)}</p>`
          : `<label>${t("itemName")}</label><select name="stockId">${stock.map(s => `<option value="${s.id}">${esc(s.owner)} — ${esc(s.name)} (${s.qty})</option>`).join("")}</select>`}
        <label>${t("qty")}</label><input name="qty" type="number" step="0.0001" value="${esc(row?.qty ?? "")}" required>
        <label>${t("date")}</label><input name="at" type="date" value="${today()}">
        ${row ? "" : `<label>${t("note")}</label><input name="note">`}
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#df").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          if (row) {
            await api("/api/warehouse/factory-debt/" + row.stockId, { method: "PUT", body: JSON.stringify({
              qty: Money.parse(fd.get("qty")), at: fd.get("at")
            }) });
          } else {
            await api("/api/warehouse/factory-debt", { method: "POST", body: JSON.stringify({
              stockId: Number(fd.get("stockId")), qty: Money.parse(fd.get("qty")), at: fd.get("at"), note: fd.get("note")
            }) });
          }
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#add").onclick = () => openDebt(null);
    root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openDebt(rows.find(x => x.stockId == b.dataset.ed)));
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
      if (!await confirmDialog(t("askDeleteDebt"))) return;
      try { await api("/api/warehouse/factory-debt/" + b.dataset.del, { method: "DELETE" }); render(); }
      catch (err) { toast(err.message, true); }
    });
  }

  async function pageSales() {
    const parties = await api("/api/parties");
    let stock = [];
    const f = { partyId: "", from: "", to: "", q: "" };
    shell(`<div class="toolbar"><button class="btn" id="ns">${t("newSale")}</button></div>
      <h3>${t("inStock")}</h3>
      <div id="st-box"></div>
      <h3 class="mt">${t("history")}</h3>
      <div class="toolbar filters">
        <div><label>${t("customer")}</label>
          <select id="sa-pid"><option value="">${t("all")}</option>${parties.map(p => `<option value="${p.id}">${esc(p.name)}</option>`).join("")}</select>
        </div>
        <div><label>${t("fromDate")}</label><input id="sa-from" type="date"></div>
        <div><label>${t("toDate")}</label><input id="sa-to" type="date"></div>
        <div class="grow"><label>${t("search")}</label><input id="sa-q" placeholder="${esc(t("itemName") + " / " + t("customer"))}" autocomplete="off"></div>
        <button class="btn" id="sa-go">${t("apply")}</button>
        <button class="btn ghost" type="button" id="sa-reset">${t("reset")}</button>
      </div>
      <p class="muted" id="sa-tot"></p>
      <div id="hi-box"></div>`);
    const readF = () => {
      f.partyId = root.querySelector("#sa-pid").value;
      f.from = root.querySelector("#sa-from").value;
      f.to = root.querySelector("#sa-to").value;
      f.q = root.querySelector("#sa-q").value.trim();
    };
    const paintStock = () => {
      root.querySelector("#st-box").innerHTML = `<div class="card table-card"><table><thead><tr>
        <th>${t("owner")}</th><th>${t("itemName")}</th><th>${t("qty")}</th><th class="col-act"></th></tr></thead>
        <tbody>${stock.map(r => `<tr>
          <td>${esc(r.owner)}</td><td>${esc(r.name)}</td><td>${esc(r.qty)}</td>
          <td class="col-act"><button class="btn tiny" data-s="${r.id}">${t("sell")}</button></td>
        </tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`;
      root.querySelectorAll("[data-s]").forEach(b => b.onclick = () => openSale(null, Number(b.dataset.s)));
    };
    const paintHist = (data) => {
      const rows = data.rows || [];
      root.querySelector("#sa-tot").textContent = `${t("soldQty")}: ${data.totalQty ?? 0}`;
      root.querySelector("#hi-box").innerHTML = `<div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("owner")}</th><th>${t("itemName")}</th><th>${t("qty")}</th><th>${t("note")}</th><th class="col-act"></th>
      </tr></thead>
      <tbody>${rows.map(r => `<tr>
        <td>${esc(r.at)}</td><td>${esc(r.owner)}</td><td>${esc(r.name)}</td><td>${esc(r.qty)}</td><td>${esc(r.note)}</td>
        <td class="col-act">
          <button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
          <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button>
        </td>
      </tr>`).join("") || `<tr><td colspan="6" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`;
      root.querySelectorAll("[data-ed]").forEach(b => b.onclick = () => openSale(rows.find(x => x.id == b.dataset.ed)));
      root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => {
        if (!await confirmDialog(t("askDeleteSale"))) return;
        try { await api("/api/finished/sales/" + b.dataset.del, { method: "DELETE" }); await refresh(); }
        catch (err) { toast(err.message, true); }
      });
    };
    const loadStock = async () => {
      stock = await api("/api/finished");
      paintStock();
    };
    const loadHist = async () => {
      readF();
      const qs = new URLSearchParams();
      if (f.partyId) qs.set("partyId", f.partyId);
      if (f.from) qs.set("from", f.from);
      if (f.to) qs.set("to", f.to);
      if (f.q) qs.set("q", f.q);
      const data = await api("/api/finished/sales" + (qs.toString() ? "?" + qs : ""));
      paintHist(data);
    };
    const refresh = async () => { await loadStock(); await loadHist(); };
    const openSale = (row, finishedId) => {
      const fid = row ? row.finishedId : finishedId;
      const m = openModal(`<h3>${row ? t("edit") : t("sell")}</h3><form id="sf" class="stack mt">
        ${row
          ? `<p class="muted">${esc(row.owner)} — ${esc(row.name)}</p>`
          : `<label>${t("itemName")}</label><select name="finishedId">${stock.map(s => `<option value="${s.id}" ${s.id == fid ? "selected" : ""}>${esc(s.owner)} — ${esc(s.name)} (${s.qty})</option>`).join("")}</select>`}
        <label>${t("qty")}</label><input name="qty" type="number" step="0.0001" value="${esc(row?.qty ?? "")}" required>
        <label>${t("date")}</label><input name="at" type="date" value="${esc(row?.at || today())}">
        <label>${t("note")}</label><input name="note" value="${esc(row?.note || "")}">
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#sf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          if (row) {
            await api("/api/finished/sales/" + row.id, { method: "PUT", body: JSON.stringify({
              qty: Money.parse(fd.get("qty")), at: fd.get("at"), note: fd.get("note")
            }) });
          } else {
            await api("/api/finished/sell", { method: "POST", body: JSON.stringify({
              finishedId: Number(fd.get("finishedId") || fid), qty: Money.parse(fd.get("qty")), at: fd.get("at"), note: fd.get("note")
            }) });
          }
          closeModal(); await refresh();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#ns").onclick = () => {
      if (!stock.length) { toast(t("empty"), true); return; }
      openSale(null);
    };
    const apply = async () => { await loadHist(); };
    root.querySelector("#sa-go").onclick = apply;
    root.querySelector("#sa-pid").onchange = apply;
    root.querySelector("#sa-from").onchange = apply;
    root.querySelector("#sa-to").onchange = apply;
    root.querySelector("#sa-reset").onclick = async () => {
      root.querySelector("#sa-pid").value = "";
      root.querySelector("#sa-from").value = "";
      root.querySelector("#sa-to").value = "";
      root.querySelector("#sa-q").value = "";
      await loadHist();
    };
    root.querySelector("#sa-q").oninput = debounce(apply, 220);
    await refresh();
  }

  function statsChart(d) {
    const series = d.series || [];
    if (!series.length || !series[0].points?.length) {
      return `<div class="chart-card card"><div class="k">${t("chart")}</div><p class="muted">${t("empty")}</p></div>`;
    }
    const pts = series[0].points;
    const n = pts.length;
    const dual = series.length > 1;
    const max = Math.max(1, ...series.flatMap(s => s.points.map(p => Number(p.totalQepik) || 0)));
    const W = Math.max(720, n * (dual ? 48 : 30));
    const H = 300, L = 52, R = 16, T = 16, B = 40;
    const pw = W - L - R, ph = H - T - B;
    const gw = pw / n;
    const ticks = 4;
    const yx = q => T + ph - (q / max) * ph;
    const fmt = q => {
      const azn = q / 100;
      if (azn >= 1000) return (azn / 1000).toFixed(azn >= 10000 ? 0 : 1).replace(/\.0$/, "") + "k";
      return String(Math.round(azn));
    };
    const labelAt = p => {
      if (d.grain === "month") {
        const mo = Number(String(p.at || "").split("-")[1] || "1");
        return t("m" + mo);
      }
      if (d.preset === "week" || n <= 7) {
        const dt = new Date(p.at + "T00:00:00");
        return t("wd" + ((((dt.getDay() + 6) % 7) + 1)));
      }
      return String(Number(String(p.at || "").slice(-2)));
    };
    let grid = "";
    for (let i = 0; i <= ticks; i++) {
      const q = Math.round(max * i / ticks);
      const y = yx(q);
      grid += `<line x1="${L}" x2="${W - R}" y1="${y}" y2="${y}" class="cg"/><text x="${L - 8}" y="${y + 4}" class="ct" text-anchor="end">${fmt(q)}</text>`;
    }
    let bars = "";
    if (dual) {
      const bw = Math.max(7, gw * 0.32);
      const colors = ["#0f766e", "#4338ca"];
      series.forEach((s, si) => {
        s.points.forEach((p, i) => {
          const q = Number(p.totalQepik) || 0;
          const h = (q / max) * ph;
          const x = L + i * gw + gw * 0.16 + si * (bw + 5);
          const y = T + ph - h;
          bars += `<rect x="${x.toFixed(1)}" y="${y.toFixed(1)}" width="${bw.toFixed(1)}" height="${Math.max(h, q ? 2 : 0).toFixed(1)}" rx="3" fill="${colors[si]}"><title>${esc(s.label)} · ${esc(labelAt(p))}: ${esc(p.totalAzn)} ₼</title></rect>`;
        });
      });
    } else {
      const bw = Math.max(7, gw * 0.58);
      const stack = [
        ["expenseQepik", "expenseAzn", "#0f766e", "expenses"],
        ["payrollQepik", "payrollAzn", "#4338ca", "payroll"],
        ["staffQepik", "staffAzn", "#c2410c", "staff"]
      ];
      pts.forEach((p, i) => {
        const x = L + i * gw + (gw - bw) / 2;
        let acc = 0;
        stack.forEach(([qk, ak, col, key]) => {
          const q = Number(p[qk]) || 0;
          if (!q) return;
          const h = (q / max) * ph;
          const y = T + ph - ((acc + q) / max) * ph;
          bars += `<rect x="${x.toFixed(1)}" y="${y.toFixed(1)}" width="${bw.toFixed(1)}" height="${Math.max(h, 1).toFixed(1)}" fill="${col}"><title>${esc(labelAt(p))} · ${esc(t(key))}: ${esc(p[ak])} ₼</title></rect>`;
          acc += q;
        });
      });
    }
    const step = n > 16 ? Math.ceil(n / 12) : 1;
    const xlabels = pts.map((p, i) => {
      if (i % step !== 0 && i !== n - 1) return "";
      const x = L + i * gw + gw / 2;
      return `<text x="${x.toFixed(1)}" y="${H - 14}" class="ct" text-anchor="middle">${esc(labelAt(p))}</text>`;
    }).join("");
    const legend = dual
      ? series.map((s, i) => `<span><i class="sw" style="background:${i ? "#4338ca" : "#0f766e"}"></i>${esc(s.label)}</span>`).join("")
      : `<span><i class="sw" style="background:#0f766e"></i>${t("expenses")}</span>
         <span><i class="sw" style="background:#4338ca"></i>${t("payroll")}</span>
         <span><i class="sw" style="background:#c2410c"></i>${t("staff")}</span>`;
    return `<div class="chart-card card">
      <div class="chart-head"><div class="k">${t("chart")}</div><div class="chart-legend">${legend}</div></div>
      <div class="chart-wrap"><svg viewBox="0 0 ${W} ${H}" role="img" aria-label="${t("chart")}">${grid}${bars}${xlabels}</svg></div>
    </div>`;
  }

  async function pageStats() {
    const now = new Date();
    const f = {
      preset: "month",
      year: now.getFullYear(),
      month: now.getMonth() + 1,
      year2: "",
      from: "",
      to: ""
    };
    const yearOpts = () => {
      const ys = [];
      for (let y = now.getFullYear(); y >= now.getFullYear() - 8; y--) ys.push(y);
      return ys;
    };
    const qs = () => {
      const p = new URLSearchParams();
      p.set("preset", f.preset);
      p.set("year", String(f.year));
      p.set("month", String(f.month));
      if (f.preset === "year" && f.year2 && Number(f.year2) !== f.year) p.set("year2", f.year2);
      if (f.preset === "custom") {
        if (f.from) p.set("from", f.from);
        if (f.to) p.set("to", f.to);
      }
      return "?" + p.toString();
    };
    const paint = (d) => {
      if (d.year) f.year = d.year;
      if (d.month) f.month = d.month;
      const ys = yearOpts();
      const monthVal = `${String(f.year).padStart(4, "0")}-${String(f.month).padStart(2, "0")}`;
      const extra = f.preset === "month"
        ? `<div><label>${t("month")}</label><input type="month" id="st-month" value="${esc(monthVal)}"></div>`
        : f.preset === "year"
          ? `<div><label>${t("year")}</label><select id="st-y">${ys.map(y => `<option value="${y}" ${y === f.year ? "selected" : ""}>${y}</option>`).join("")}</select></div>
             <div><label>${t("compareYear")}</label><select id="st-y2"><option value="">${t("none")}</option>${ys.map(y => `<option value="${y}" ${String(y) === String(f.year2) ? "selected" : ""}>${y}</option>`).join("")}</select></div>`
          : f.preset === "custom"
            ? `<div><label>${t("fromDate")}</label><input type="date" id="fr" value="${esc(f.from || d.from)}"></div>
               <div><label>${t("toDate")}</label><input type="date" id="to" value="${esc(f.to || d.to)}"></div>
               <button class="btn" id="go">${t("apply")}</button>`
            : "";
      const dual = (d.series || []).length > 1;
      const cards = dual
        ? `<div class="card click" id="drill"><div class="k">${esc(d.series[0].label)} · ${t("total")}</div><div class="v">${esc(d.series[0].totals.totalAzn)} ₼</div></div>
           <div class="card"><div class="k">${esc(d.series[1].label)} · ${t("total")}</div><div class="v">${esc(d.series[1].totals.totalAzn)} ₼</div></div>
           <div class="card"><div class="k">${esc(d.series[0].label)} · ${t("expenses")}</div><div class="v">${esc(d.series[0].totals.expenseAzn)} ₼</div></div>
           <div class="card"><div class="k">${esc(d.series[1].label)} · ${t("expenses")}</div><div class="v">${esc(d.series[1].totals.expenseAzn)} ₼</div></div>`
        : `<div class="card click" id="drill"><div class="k">${t("total")}</div><div class="v">${esc(d.totalAzn)} ₼</div></div>
           <div class="card"><div class="k">${t("expenses")}</div><div class="v">${esc(d.expenseAzn)} ₼</div></div>
           <div class="card"><div class="k">${t("payroll")}</div><div class="v">${esc(d.payrollAzn)} ₼</div></div>
           <div class="card"><div class="k">${t("staff")}</div><div class="v">${esc(d.staffAzn)} ₼</div></div>`;
      shell(`<div class="toolbar">
          <button class="btn ghost ${f.preset === "week" ? "on" : ""}" data-p="week">${t("week")}</button>
          <button class="btn ghost ${f.preset === "month" ? "on" : ""}" data-p="month">${t("monthP")}</button>
          <button class="btn ghost ${f.preset === "year" ? "on" : ""}" data-p="year">${t("yearP")}</button>
          <button class="btn ghost ${f.preset === "custom" ? "on" : ""}" data-p="custom">${t("custom")}</button>
        </div>
        ${extra ? `<div class="toolbar filters">${extra}</div>` : ""}
        <div class="cards">${cards}</div>
        ${statsChart(d)}
        <p class="muted">${esc(d.from)} — ${esc(d.to)}</p>`);
      root.querySelectorAll("[data-p]").forEach(b => b.onclick = () => {
        f.preset = b.dataset.p;
        if (f.preset !== "year") f.year2 = "";
        load();
      });
      const monthEl = root.querySelector("#st-month");
      if (monthEl) monthEl.onchange = () => {
        const [yy, mm] = monthEl.value.split("-");
        f.year = Number(yy); f.month = Number(mm); load();
      };
      const yEl = root.querySelector("#st-y");
      const y2El = root.querySelector("#st-y2");
      if (yEl) yEl.onchange = () => { f.year = Number(yEl.value); load(); };
      if (y2El) y2El.onchange = () => { f.year2 = y2El.value; load(); };
      root.querySelector("#go")?.addEventListener("click", () => {
        f.from = root.querySelector("#fr").value;
        f.to = root.querySelector("#to").value;
        load();
      });
      root.querySelector("#drill")?.addEventListener("click", () => {
        openModal(`<h3>${t("drill")}</h3>
          <table><thead><tr><th>${t("date")}</th><th></th><th>${t("itemName")}</th><th>${t("total")}</th><th>${t("note")}</th></tr></thead>
          <tbody>${(d.lines || []).map(l => `<tr><td>${esc(l.at)}</td><td>${esc(l.kind)}</td><td>${esc(l.title)}</td>
            <td class="money">${esc(l.amountAzn)}</td><td>${esc(l.note)}</td></tr>`).join("") || `<tr><td colspan="5">${t("empty")}</td></tr>`}</tbody></table>
          <div class="mt"><button class="btn ghost" id="cx">${t("close")}</button></div>`, true);
        modalRoot.querySelector("#cx").onclick = closeModal;
      });
    };
    const load = async () => paint(await api("/api/stats" + qs()));
    await load();
  }

  async function pageUsers() {
    const [users, facs] = await Promise.all([api("/api/users"), api("/api/factories")]);
    shell(`<div class="toolbar"><button class="btn" id="add">${t("add")}</button></div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("email")}</th><th>${t("role")}</th><th>${t("factories")}</th><th>${t("active")}</th><th></th>
      </tr></thead><tbody>
      ${users.map(u => `<tr>
        <td>${esc(u.email)}</td><td>${esc(u.role)}</td>
        <td>${esc(u.factories.map(f => f.name).join(", "))}</td>
        <td>${u.isActive ? t("yes") : t("no")}</td>
        <td><button class="btn ghost tiny" data-tg="${u.id}">on/off</button></td>
      </tr>`).join("")}</tbody></table></div>`);
    root.querySelector("#add").onclick = () => {
      const m = openModal(`<h3>${t("users")}</h3><form id="uf" class="stack mt">
        <label>${t("email")}</label><input name="email" type="email" required>
        <label>${t("password")}</label><input name="password" type="password" required>
        <label>${t("password2")}</label><input name="password2" type="password" required>
        <label>${t("role")}</label><select name="role"><option>Operator</option><option>Admin</option></select>
        ${facs.map(f => `<label class="row"><input type="checkbox" name="fid" value="${f.id}"> ${esc(f.name)}</label>`).join("")}
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#uf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/users", { method: "POST", body: JSON.stringify({
            email: fd.get("email"), password: fd.get("password"), password2: fd.get("password2"),
            role: fd.get("role"), factoryIds: fd.getAll("fid").map(Number)
          }) });
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelectorAll("[data-tg]").forEach(b => b.onclick = async () => { await api("/api/users/" + b.dataset.tg + "/toggle", { method: "POST" }); render(); });
  }

  async function pageFactories() {
    const rows = await api("/api/factories");
    shell(`<div class="toolbar"><button class="btn" id="add">${t("add")}</button></div>
      <div class="card table-card"><table><thead><tr><th>${t("name")}</th><th>${t("code")}</th><th>${t("active")}</th></tr></thead>
      <tbody>${rows.map(r => `<tr><td>${esc(r.name)}</td><td>${esc(r.code)}</td><td>${r.isActive ? t("yes") : t("no")}</td></tr>`).join("")}</tbody></table></div>`);
    root.querySelector("#add").onclick = () => {
      const m = openModal(`<h3>${t("factories")}</h3><form id="ff" class="stack mt">
        <label>${t("name")}</label><input name="name" required>
        <label>${t("code")}</label><input name="code" required>
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ff").onsubmit = async e => {
        e.preventDefault();
        const fd = Object.fromEntries(new FormData(e.target).entries());
        try { await api("/api/factories", { method: "POST", body: JSON.stringify({ ...fd, isActive: true }) }); closeModal(); render(); }
        catch (err) { toast(err.message, true); }
      };
    };
  }

  async function render() {
    try {
      if (state.screen === "login") return loginView();
      if (state.screen === "otp") return otpView();
      if (state.screen === "factory") return factoryView();
      const pages = {
        dash: pageDash, employees: pageEmployees, payroll: pagePayroll, staff: pageStaff,
        expenses: pageExpenses, customers: pageCustomers, payables: pagePayables, parties: pageParties, warehouse: pageWarehouse, kupaj: pageKupaj,
        production: pageProduction, finished: pageFinished, returns: pageReturns,
        factoryDebt: pageFactoryDebt, sales: pageSales, stats: pageStats,
        users: pageUsers, factories: pageFactories
      };
      await (pages[state.page] || pageDash)();
    } catch (e) {
      if (e.message === "auth") return loginView();
      toast(e.message, true);
      if (state.screen === "app") shell(`<div class="card">${esc(e.message)}</div>`);
    }
  }

  (async () => {
    try { await loadMe(); state.screen = state.me?.factory ? "app" : "factory"; }
    catch { state.screen = "login"; }
    render();
  })();
})();
