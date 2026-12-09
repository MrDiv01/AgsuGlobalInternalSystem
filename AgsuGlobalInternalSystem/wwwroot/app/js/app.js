(() => {
  const root = document.getElementById("root");
  const modalRoot = document.getElementById("modal-root");
  const toastRoot = document.getElementById("toast-root");
  const CATS = ["Bottle", "Cap", "Capsule", "Box", "Label", "Excise"];
  const today = () => new Date().toISOString().slice(0, 10);

  const state = {
    lang: localStorage.getItem("agsu.lang") || "az",
    screen: "boot", me: null, page: "dash", email: "", devOtp: null, cat: "Box"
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
    modalRoot.innerHTML = `<div class="overlay"><div class="modal ${wide ? "wide" : ""}">${inner}</div></div>`;
    modalRoot.querySelector(".overlay").addEventListener("click", e => { if (e.target.classList.contains("overlay")) closeModal(); });
    return modalRoot.querySelector(".modal");
  }
  function closeModal() { modalRoot.innerHTML = ""; }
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

  function loginView() {
    root.innerHTML = `<div class="auth-wrap"><div class="auth-card">
      <div class="row" style="justify-content:space-between"><div class="brand-login"><div class="brand-mark">AG</div><h1 class="logo">${t("brand")}</h1></div>${langBar()}</div>
      <p class="muted">${t("tagline")}</p>
      <form class="stack mt" id="login-form">
        <div><label>${t("email")}</label><input name="email" type="email" required value="admin@agsuglobal.az"></div>
        <div><label>${t("password")}</label><input name="password" type="password" required value="Admin@123"></div>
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

  const nav = [
    ["g", "groupHr"], ["dash", "dash"], ["employees", "employees"], ["payroll", "payroll"], ["staff", "staff"],
    ["g", "groupFin"], ["expenses", "expenses"], ["customers", "customers"], ["stats", "stats"],
    ["g", "groupWh"], ["warehouse", "warehouse"], ["production", "production"], ["finished", "finished"],
    ["returns", "returns"], ["factoryDebt", "factoryDebt"], ["sales", "sales"],
    ["g", "groupSys"], ["users", "users", true], ["factories", "factories", true]
  ];

  const ic = (d) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
  const icons = {
    dash: ic('<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>'),
    employees: ic('<path d="M16 21v-2a4 4 0 0 0-4-4H7a4 4 0 0 0-4 4v2"/><circle cx="9.5" cy="7" r="3.5"/><path d="M21 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a3.5 3.5 0 0 1 0 6.75"/>'),
    payroll: ic('<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 10h18"/><path d="M8 15h2"/>'),
    staff: ic('<path d="M12 12a4 4 0 1 0-4-4 4 4 0 0 0 4 4z"/><path d="M4 21a8 8 0 0 1 16 0"/>'),
    expenses: ic('<path d="M12 1v22"/><path d="M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6"/>'),
    customers: ic('<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/>'),
    stats: ic('<path d="M4 19V9"/><path d="M12 19V5"/><path d="M20 19v-7"/>'),
    warehouse: ic('<path d="M3 10 12 3l9 7v10a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1Z"/><path d="M9 21v-8h6v8"/>'),
    production: ic('<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.2A1.7 1.7 0 0 0 8 19.4a1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1A1.7 1.7 0 0 0 3.6 15a1.7 1.7 0 0 0-1.5-1H2a2 2 0 1 1 0-4h.2A1.7 1.7 0 0 0 3.6 9a1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1A1.7 1.7 0 0 0 8 4.6 1.7 1.7 0 0 0 9 3.1V3a2 2 0 1 1 4 0v.2a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1A1.7 1.7 0 0 0 20.4 9a1.7 1.7 0 0 0 1.5 1H22a2 2 0 1 1 0 4h-.2a1.7 1.7 0 0 0-1.5 1z"/>'),
    finished: ic('<path d="M21 8v13H3V8"/><path d="M1 4h22v4H1z"/><path d="M10 12h4"/>'),
    returns: ic('<path d="M3 12a9 9 0 1 0 3-6.7"/><path d="M3 4v5h5"/>'),
    factoryDebt: ic('<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>'),
    sales: ic('<circle cx="9" cy="19" r="2"/><circle cx="17" cy="19" r="2"/><path d="M3 5h2l2.5 10h11l2-6H7"/>'),
    users: ic('<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/>'),
    factories: ic('<rect x="3" y="10" width="7" height="11"/><rect x="14" y="6" width="7" height="15"/><path d="M10 10V6l4-3v3"/>')
  };

  function shell(inner) {
    const f = state.me?.factory;
    const admin = state.me?.role === "Admin";
    root.innerHTML = `<div class="app">
      <aside class="side">
        <div class="brand">
          <div class="brand-mark">AG</div>
          <div><div class="logo">${t("brand")}</div><div class="muted brand-sub">${esc(f?.name || t("tagline"))}</div></div>
        </div>
        ${nav.map(n => {
          if (n[0] === "g") return `<div class="nav-group">${t(n[1])}</div>`;
          if (n[2] && !admin) return "";
          return `<button class="nav-btn ${state.page === n[0] ? "on" : ""}" data-page="${n[0]}">${icons[n[0]] || ""}${t(n[1])}</button>`;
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
          <div><h2>${t(state.page)}</h2><p class="muted page-sub">${esc(f?.name || "")}</p></div>
          ${langBar()}
        </div>
        <div id="page">${inner}</div>
      </section>
    </div>`;
    bindLang(root);
    root.querySelectorAll("[data-page]").forEach(b => b.onclick = () => { state.page = b.dataset.page; render(); });
    root.querySelector("#out").onclick = async () => { await api("/api/auth/logout", { method: "POST" }); state.me = null; state.screen = "login"; render(); };
    root.querySelector("#switch-f").onclick = () => { state.screen = "factory"; render(); };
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
    root.querySelectorAll("[data-go]").forEach(c => c.onclick = () => { state.page = c.dataset.go; render(); });
  }

  async function pageEmployees() {
    const rows = await api("/api/employees");
    shell(`<div class="toolbar"><button class="btn" id="add">${t("add")}</button></div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("lastName")}</th><th>${t("firstName")}</th><th>${t("fatherName")}</th>
        <th>${t("fin")}</th><th>${t("serial")}</th><th>${t("phone")}</th><th>${t("hireDate")}</th><th></th>
      </tr></thead><tbody>
      ${rows.map(r => `<tr>
        <td>${esc(r.lastName)}</td><td>${esc(r.firstName)}</td><td>${esc(r.fatherName)}</td>
        <td>${esc(r.fin)}</td><td>${esc(r.serialNumber)}</td><td>${esc(r.phone)}</td><td>${esc(r.hireDate)}</td>
        <td><button class="btn ghost tiny" data-ed="${r.id}">${t("edit")}</button>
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
    const data = await api("/api/payroll");
    const emps = await api("/api/employees");
    shell(`<div class="toolbar"><button class="btn" id="as">${t("assignSalary")}</button></div>
      <div class="cards">
        <div class="card"><div class="k">${t("assigned")}</div><div class="v">${esc(data.totals.assignedAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("paid")}</div><div class="v ok">${esc(data.totals.paidAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("deductions")}</div><div class="v bad">${esc(data.totals.deductionsAzn)} ₼</div></div>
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
        <td><button class="btn tiny" data-p="${r.employeeId}">${t("pay")}</button>
            <button class="btn ghost tiny" data-d="${r.employeeId}">${t("deduct")}</button></td>
      </tr>`).join("") || `<tr><td colspan="8" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>`);
    const empOpts = emps.map(e => `<option value="${e.id}">${esc(e.fullName)}</option>`).join("");
    root.querySelector("#as").onclick = () => {
      const now = new Date();
      const m = openModal(`<h3>${t("assignSalary")}</h3>
        <form id="af" class="stack mt">
          <label>${t("employees")}</label><select name="employeeId">${empOpts}</select>
          <div class="grid2">
            <div><label>${t("year")}</label><input name="year" type="number" value="${now.getFullYear()}"></div>
            <div><label>${t("month")}</label><input name="month" type="number" min="1" max="12" value="${now.getMonth() + 1}"></div>
            <div><label>${t("mode")}</label><select name="mode"><option value="Monthly">${t("monthly")}</option><option value="Daily">${t("daily")}</option></select></div>
            <div><label>${t("salary")}</label><input name="salaryAzn" type="number" step="0.01" value="500.00"></div>
            <div><label>${t("days")}</label><input name="workedDays" type="number" value="0"></div>
            <div><label>${t("hasAdvance")}</label><select name="hasAdvance"><option value="false">${t("no")}</option><option value="true">${t("yes")}</option></select></div>
          </div>
          <div id="adv" style="display:none"><label>${t("advance")}</label><input name="advanceAzn" type="number" step="0.01" value="0"></div>
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      m.querySelector("[name=hasAdvance]").onchange = e => { m.querySelector("#adv").style.display = e.target.value === "true" ? "block" : "none"; };
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#af").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/payroll/assign", { method: "POST", body: JSON.stringify({
            employeeId: Number(fd.get("employeeId")), year: Number(fd.get("year")), month: Number(fd.get("month")),
            mode: fd.get("mode"), salaryAzn: Money.parse(fd.get("salaryAzn")), workedDays: Number(fd.get("workedDays") || 0),
            hasAdvance: fd.get("hasAdvance") === "true", advanceAzn: Money.parse(fd.get("advanceAzn"))
          }) });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const payModal = (id) => {
      const m = openModal(`<h3>${t("pay")}</h3>
        <form id="pf" class="stack mt">
          <label>${t("date")}</label><input name="paidAt" type="date" value="${today()}">
          <label>${t("cash")}</label><input name="cashAzn" type="number" step="0.01" value="0">
          <div class="grid2">
            <div><label>${t("productName")}</label><input name="productName"></div>
            <div><label>${t("qty")}</label><input name="productQty" type="number" step="0.0001" value="0"></div>
            <div><label>${t("unit")}</label><input name="productUnitAzn" type="number" step="0.01" value="0"></div>
          </div>
          <div class="live-total" id="lt">${t("total")}: 0.00 ₼</div>
          <label>${t("note")}</label><input name="note">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      const upd = () => {
        const cash = Money.fromAzn(m.querySelector("[name=cashAzn]").value);
        const kind = Money.lineTotal(m.querySelector("[name=productUnitAzn]").value, m.querySelector("[name=productQty]").value);
        m.querySelector("#lt").textContent = `${t("total")}: ${Money.fmt(cash + kind)}`;
      };
      m.querySelectorAll("input").forEach(i => i.oninput = upd);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#pf").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/payroll/pay", { method: "POST", body: JSON.stringify({
            employeeId: id, paidAt: fd.get("paidAt"), cashAzn: Money.parse(fd.get("cashAzn")),
            productName: fd.get("productName"), productQty: Money.parse(fd.get("productQty")),
            productUnitAzn: Money.parse(fd.get("productUnitAzn")), note: fd.get("note")
          }) });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const dedModal = (id) => {
      const m = openModal(`<h3>${t("deduct")}</h3>
        <form id="df" class="stack mt">
          <label>${t("date")}</label><input name="appliedAt" type="date" value="${today()}">
          <label>${t("total")}</label><input name="amountAzn" type="number" step="0.01" required>
          <label>${t("note")}</label><textarea name="note" required></textarea>
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#df").onsubmit = async (e) => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/payroll/deduct", { method: "POST", body: JSON.stringify({
            employeeId: id, appliedAt: fd.get("appliedAt"), amountAzn: Money.parse(fd.get("amountAzn")), note: fd.get("note")
          }) });
          closeModal(); toast("OK"); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    const hist = async (id) => {
      const h = await api("/api/payroll/" + id + "/history");
      openModal(`<h3>${esc(h.employee.fullName)}</h3><p class="muted">${t("history")}</p>
        <table><thead><tr><th>${t("date")}</th><th>${t("cash")}</th><th>${t("product")}</th><th>${t("inKind")}</th></tr></thead>
        <tbody>${h.payments.map(p => `<tr><td>${esc(p.paidAt)}</td><td>${esc(p.cashAzn)}</td>
          <td>${esc(p.productName)} × ${esc(p.productQty)}</td><td>${esc(p.inKindAzn)}</td></tr>`).join("") || `<tr><td colspan="4">${t("empty")}</td></tr>`}</tbody></table>
        <h4>${t("deductions")}</h4>
        <table><thead><tr><th>${t("date")}</th><th>${t("total")}</th><th>${t("note")}</th></tr></thead>
        <tbody>${h.deductions.map(d => `<tr><td>${esc(d.appliedAt)}</td><td>${esc(d.amountAzn)}</td><td>${esc(d.note)}</td></tr>`).join("") || `<tr><td colspan="3">${t("empty")}</td></tr>`}</tbody></table>
        <div class="mt"><button class="btn ghost" id="cx">${t("close")}</button></div>`, true);
      modalRoot.querySelector("#cx").onclick = closeModal;
    };
    root.querySelectorAll("[data-p]").forEach(b => b.onclick = () => payModal(Number(b.dataset.p)));
    root.querySelectorAll("[data-d]").forEach(b => b.onclick = () => dedModal(Number(b.dataset.d)));
    root.querySelectorAll("[data-h]").forEach(b => b.onclick = () => hist(Number(b.dataset.h)));
  }

  async function pageStaff() {
    const data = await api("/api/staff");
    shell(`<div class="toolbar">
        <button class="btn" id="cs">${t("createStaff")}</button>
        <button class="btn ghost" id="wd">${t("withdraw")}</button>
      </div>
      <div class="cards"><div class="card"><div class="k">${t("staff")}</div><div class="v">${esc(data.totalAzn)} ₼</div></div></div>
      <div class="wh">
        <div class="card"><h3>${t("staff")}</h3>
          ${data.people.map(p => `<div class="row mt"><strong>${esc(p.fullName)}</strong><span class="muted">${esc(p.title)}</span></div>`).join("") || `<p class="muted">${t("empty")}</p>`}
        </div>
        <div class="card table-card"><table><thead><tr><th>${t("date")}</th><th>${t("staff")}</th><th>${t("total")}</th><th>${t("note")}</th></tr></thead>
        <tbody>${data.withdrawals.map(w => `<tr><td>${esc(w.takenAt)}</td><td>${esc(w.staff)}</td><td class="money">${esc(w.amountAzn)}</td><td>${esc(w.note)}</td></tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>
      </div>`);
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
    root.querySelector("#wd").onclick = () => {
      const m = openModal(`<h3>${t("withdraw")}</h3><form id="wf" class="stack mt">
        <label>${t("staff")}</label><select name="staffMemberId">${data.people.map(p => `<option value="${p.id}">${esc(p.fullName)}</option>`).join("")}</select>
        <label>${t("total")}</label><input name="amountAzn" type="number" step="0.01" required>
        <label>${t("note")}</label><textarea name="note" required></textarea>
        <label>${t("date")}</label><input name="takenAt" type="date" value="${today()}">
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#wf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/staff/withdraw", { method: "POST", body: JSON.stringify({
            staffMemberId: Number(fd.get("staffMemberId")), amountAzn: Money.parse(fd.get("amountAzn")),
            note: fd.get("note"), takenAt: fd.get("takenAt")
          }) });
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
  }

  async function pageExpenses() {
    const data = await api("/api/expenses");
    shell(`<div class="toolbar">
        <button class="btn" id="addh">${t("household")}</button>
        <button class="btn ghost" id="addb">${t("business")}</button>
      </div>
      <div class="cards">
        <div class="card"><div class="k">${t("household")}</div><div class="v">${esc(data.totals.householdAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("business")}</div><div class="v">${esc(data.totals.businessAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("total")}</div><div class="v">${esc(data.totals.allAzn)} ₼</div></div>
      </div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th></th><th>${t("itemName")}</th><th>${t("qty")}</th><th>${t("unit")}</th><th>${t("total")}</th><th></th>
      </tr></thead><tbody>
      ${data.rows.map(r => `<tr>
        <td>${esc(r.spentAt)}</td><td>${r.category === "Business" ? t("business") : t("household")}</td>
        <td>${esc(r.name)}</td><td>${esc(r.quantity)}</td><td class="money">${esc(r.unitPriceAzn)}</td>
        <td class="money">${esc(r.totalAzn)}</td>
        <td><button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button></td>
      </tr>`).join("") || `<tr><td colspan="7" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>`);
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
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelector("#addh").onclick = () => openExp("Household");
    root.querySelector("#addb").onclick = () => openExp("Business");
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => { await api("/api/expenses/" + b.dataset.del, { method: "DELETE" }); render(); });
  }

  async function pageCustomers() {
    const data = await api("/api/customers");
    shell(`<div class="toolbar"><button class="btn" id="add">${t("add")}</button></div>
      <div class="cards">
        <div class="card"><div class="k">${t("total")}</div><div class="v">${esc(data.totals.totalAzn)} ₼</div></div>
        <div class="card"><div class="k">${t("remaining")}</div><div class="v warn">${esc(data.totals.remainingAzn)} ₼</div></div>
      </div>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("customer")}</th><th>${t("productName")}</th><th>${t("total")}</th>
        <th>${t("official")}</th><th>${t("unofficial")}</th><th>${t("remaining")}</th><th>${t("due")}</th><th></th>
      </tr></thead><tbody>
      ${data.rows.map(r => `<tr>
        <td>${esc(r.dealDate)}</td><td>${esc(r.customerName)}</td><td>${esc(r.productName)}</td>
        <td class="money">${esc(r.totalAzn)}</td><td>${esc(r.officialPaidAzn)}</td><td>${esc(r.unofficialPaidAzn)}</td>
        <td class="money ${r.overdue ? "bad" : ""}">${esc(r.remainingAzn)}</td><td>${esc(r.dueDate)}</td>
        <td>${r.invoicePath ? `<a href="${esc(r.invoicePath)}" target="_blank">IMG</a>` : ""}
            <button class="btn danger tiny" data-del="${r.id}">${t("delete")}</button></td>
      </tr>`).join("") || `<tr><td colspan="9" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>`);
    root.querySelector("#add").onclick = () => {
      const m = openModal(`<h3>${t("customers")}</h3>
        <form id="cf" class="stack mt">
          <div class="grid2">
            <div><label>${t("date")}</label><input name="dealDate" type="date" value="${today()}"></div>
            <div><label>${t("due")}</label><input name="dueDate" type="date" value="${today()}"></div>
            <div><label>${t("customer")}</label><input name="customerName" required></div>
            <div><label>${t("productName")}</label><input name="productName"></div>
            <div><label>${t("total")}</label><input name="totalAzn" type="number" step="0.01" value="0"></div>
            <div><label>${t("official")}</label><input name="officialPaidAzn" type="number" step="0.01" value="0"></div>
            <div><label>${t("unofficial")}</label><input name="unofficialPaidAzn" type="number" step="0.01" value="0"></div>
            <div><label>${t("goods")}</label><input name="goodsValueAzn" type="number" step="0.01" value="0"></div>
          </div>
          <div class="live-total" id="lt">${t("remaining")}: 0.00 ₼</div>
          <label>${t("invoice")}</label><input name="invoice" type="file" accept="image/*">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      const upd = () => m.querySelector("#lt").textContent = `${t("remaining")}: ${Money.fmt(Money.debt(m.querySelector("[name=totalAzn]").value, m.querySelector("[name=officialPaidAzn]").value, m.querySelector("[name=unofficialPaidAzn]").value))}`;
      m.querySelectorAll("input").forEach(i => i.oninput = upd);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#cf").onsubmit = async e => {
        e.preventDefault();
        try {
          const body = await api("/api/customers", { method: "POST", body: new FormData(e.target) });
          closeModal(); toast(t("remaining") + ": " + body.remainingAzn + " ₼"); render();
        } catch (err) { toast(err.message, true); }
      };
    };
    root.querySelectorAll("[data-del]").forEach(b => b.onclick = async () => { await api("/api/customers/" + b.dataset.del, { method: "DELETE" }); render(); });
  }

  async function pageWarehouse() {
    const [parties, stock] = await Promise.all([api("/api/parties"), api("/api/warehouse/stock?category=" + state.cat)]);
    shell(`<div class="wh">
      <div class="card">
        <h3>${t("createParty")}</h3>
        <form id="pf" class="stack mt">
          <input name="name" required placeholder="${t("customer")}">
          <input name="phone" placeholder="${t("phone")}">
          <button class="btn">${t("save")}</button>
        </form>
        <div class="mt">${parties.map(p => `<div class="row mt"><strong>${esc(p.name)}</strong></div>`).join("")}</div>
      </div>
      <div>
        <div class="pills mb">${CATS.map(c => `<button class="${state.cat === c ? "on" : ""}" data-cat="${c}">${t(c)}</button>`).join("")}</div>
        <div class="toolbar"><button class="btn" id="rc">${t("receipt")}</button></div>
        <div class="card table-card"><table><thead><tr>
          <th>${t("owner")}</th><th>${t("itemName")}</th><th>${t("manufacturer")}</th><th>${t("qty")}</th>
          <th>${t("unit")}</th><th>${t("minQty")}</th>
        </tr></thead><tbody>
        ${stock.map(s => `<tr class="${s.low ? "bad" : ""}">
          <td>${esc(s.owner)}</td><td>${esc(s.name)}${s.boxName ? " / " + esc(s.boxName) : ""}</td>
          <td>${esc(s.manufacturer)}</td><td>${esc(s.qty)}</td><td>${esc(s.unitPriceAzn)}</td>
          <td>${esc(s.minQty)}</td>
        </tr>`).join("") || `<tr><td colspan="6" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>
      </div>
    </div>`);
    root.querySelectorAll("[data-cat]").forEach(b => b.onclick = () => { state.cat = b.dataset.cat; render(); });
    root.querySelector("#pf").onsubmit = async e => {
      e.preventDefault();
      const fd = Object.fromEntries(new FormData(e.target).entries());
      try { await api("/api/parties", { method: "POST", body: JSON.stringify(fd) }); render(); }
      catch (err) { toast(err.message, true); }
    };
    root.querySelector("#rc").onclick = () => {
      const isBox = state.cat === "Box";
      const isExc = state.cat === "Excise";
      const m = openModal(`<h3>${t("receipt")} — ${t(state.cat)}</h3>
        <form id="rf" class="stack mt">
          ${isExc ? "" : `<label>${t("owner")}</label><select name="partyId">${parties.map(p => `<option value="${p.id}">${esc(p.name)}</option>`).join("")}</select>`}
          <div class="grid2">
            <div><label>${t("manufacturer")}</label><input name="manufacturer"></div>
            <div><label>${t("itemName")}</label><input name="name" required></div>
            ${isBox ? `<div><label>${t("boxName")}</label><input name="boxName"></div><div><label>${t("inner")}</label><input name="innerCount" type="number" step="0.0001" value="0"></div>` : ""}
            <div><label>${t("volume")}</label><input name="volume"></div>
            <div><label>${t("qty")}</label><input name="qty" type="number" step="0.0001" value="10"></div>
            <div><label>${t("damage")}</label><input name="damageQty" type="number" step="0.0001" value="0"></div>
            ${isExc ? "" : `<div><label>${t("unit")}</label><input name="unitPriceAzn" type="number" step="0.01" value="0"></div>`}
            <div><label>${t("minQty")}</label><input name="minQty" type="number" step="0.0001" value="0"></div>
          </div>
          <div class="live-total" id="lt">${t("damagePct")}: 0%</div>
          <label>${t("date")}</label><input name="at" type="date" value="${today()}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`);
      const upd = () => m.querySelector("#lt").textContent = `${t("damagePct")}: ${Money.damagePct(m.querySelector("[name=qty]").value, m.querySelector("[name=damageQty]").value)}%`;
      m.querySelectorAll("input").forEach(i => i.oninput = upd);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#rf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          const r = await api("/api/warehouse/receipt", { method: "POST", body: JSON.stringify({
            partyId: fd.get("partyId") ? Number(fd.get("partyId")) : null,
            category: state.cat, manufacturer: fd.get("manufacturer"), name: fd.get("name"),
            boxName: fd.get("boxName") || "", innerCount: Money.parse(fd.get("innerCount")),
            volume: fd.get("volume"), qty: Money.parse(fd.get("qty")), damageQty: Money.parse(fd.get("damageQty")),
            unitPriceAzn: Money.parse(fd.get("unitPriceAzn")), minQty: Money.parse(fd.get("minQty")), at: fd.get("at")
          }) });
          closeModal(); toast(`${t("damagePct")}: ${r.damagePercent}%`); render();
        } catch (err) { toast(err.message, true); }
      };
    };
  }

  async function pageProduction() {
    const [parties, stock, orders, loans] = await Promise.all([
      api("/api/parties"), api("/api/warehouse/stock"), api("/api/production"), api("/api/warehouse/loans")
    ]);
    shell(`<div class="toolbar"><button class="btn" id="pr">${t("produce")}</button></div>
      <h3>${t("loans")}</h3>
      <div class="card table-card"><table><thead><tr>
        <th>${t("date")}</th><th>${t("borrower")}</th><th>${t("lender")}</th><th>${t("itemName")}</th><th>${t("qty")}</th>
      </tr></thead><tbody>
      ${loans.map(l => `<tr><td>${esc(l.at)}</td><td>${esc(l.borrower)}</td><td>${esc(l.lender)}</td>
        <td>${esc(l.materialName)}</td><td>${esc(l.qty)}</td></tr>`).join("") || `<tr><td colspan="5" class="empty">${t("empty")}</td></tr>`}
      </tbody></table></div>
      <h3 class="mt">${t("production")}</h3>
      <div class="card table-card"><table><thead><tr><th>${t("date")}</th><th>${t("customer")}</th><th>${t("productName")}</th><th>${t("output")}</th></tr></thead>
      <tbody>${orders.map(o => `<tr><td>${esc(o.at)}</td><td>${esc(o.customer)}</td><td>${esc(o.productName)}</td><td>${esc(o.outputQty)}</td></tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    root.querySelector("#pr").onclick = () => {
      const m = openModal(`<h3>${t("produce")}</h3>
        <form id="prf" class="stack mt">
          <label>${t("customer")}</label><select name="partyId">${parties.map(p => `<option value="${p.id}">${esc(p.name)}</option>`).join("")}</select>
          <div class="grid2">
            <div><label>${t("productName")}</label><input name="productName" value="Araq" required></div>
            <div><label>${t("output")}</label><input name="outputQty" type="number" step="0.0001" value="5"></div>
          </div>
          <label>${t("materials")}</label>
          <div id="lines"></div>
          <button type="button" class="btn ghost tiny" id="addm">+ ${t("materials")}</button>
          <label>${t("date")}</label><input name="at" type="date" value="${today()}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div>
        </form>`, true);
      const addLine = () => {
        const wrap = document.createElement("div");
        wrap.className = "grid2 mt";
        wrap.innerHTML = `<select name="stockId">${stock.map(s => `<option value="${s.id}">${esc(s.owner)} — ${esc(s.name)} (${s.qty})</option>`).join("")}</select>
          <input name="qty" type="number" step="0.0001" value="1" placeholder="${t("qty")}">`;
        m.querySelector("#lines").appendChild(wrap);
      };
      addLine();
      m.querySelector("#addm").onclick = addLine;
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#prf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        const stockIds = fd.getAll("stockId");
        const qtys = fd.getAll("qty");
        try {
          const r = await api("/api/production", { method: "POST", body: JSON.stringify({
            partyId: Number(fd.get("partyId")), productName: fd.get("productName"),
            outputQty: Money.parse(fd.get("outputQty")), at: fd.get("at"),
            materials: stockIds.map((id, i) => ({ stockId: Number(id), qty: Money.parse(qtys[i]) }))
          }) });
          closeModal();
          toast(r.loans?.length ? `${t("loans")}: ${r.loans.map(x => x.qty + " " + x.materialName).join(", ")}` : "OK");
          render();
        } catch (err) { toast(err.message, true); }
      };
    };
  }

  async function pageFinished() {
    const [parties, rows] = await Promise.all([api("/api/parties"), api("/api/finished")]);
    shell(`<div class="toolbar"><button class="btn" id="add">${t("receiveFinished")}</button></div>
      <div class="card table-card"><table><thead><tr><th>${t("owner")}</th><th>${t("itemName")}</th><th>${t("qty")}</th></tr></thead>
      <tbody>${rows.map(r => `<tr><td>${esc(r.owner)}</td><td>${esc(r.name)}</td><td>${esc(r.qty)}</td></tr>`).join("") || `<tr><td colspan="3" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    root.querySelector("#add").onclick = () => {
      const m = openModal(`<h3>${t("receiveFinished")}</h3><form id="ff" class="stack mt">
        <label>${t("customer")}</label><select name="partyId">${parties.map(p => `<option value="${p.id}">${esc(p.name)}</option>`).join("")}</select>
        <label>${t("itemName")}</label><input name="name" required>
        <label>${t("qty")}</label><input name="qty" type="number" step="0.0001" required>
        <label>${t("date")}</label><input name="at" type="date" value="${today()}">
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#ff").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/finished", { method: "POST", body: JSON.stringify({
            partyId: Number(fd.get("partyId")), name: fd.get("name"), qty: Money.parse(fd.get("qty")), at: fd.get("at")
          }) });
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
  }

  async function pageReturns() {
    const [stock, rows] = await Promise.all([api("/api/warehouse/stock"), api("/api/returns")]);
    shell(`<div class="toolbar"><button class="btn" id="add">${t("add")}</button></div>
      <div class="card table-card"><table><thead><tr><th>${t("date")}</th><th>${t("itemName")}</th><th>${t("owner")}</th><th>${t("qty")}</th></tr></thead>
      <tbody>${rows.map(r => `<tr><td>${esc(r.at)}</td><td>${esc(r.name)}</td><td>${esc(r.owner)}</td><td>${esc(r.qty)}</td></tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}</tbody></table></div>`);
    root.querySelector("#add").onclick = () => {
      const m = openModal(`<h3>${t("returns")}</h3><form id="rf" class="stack mt">
        <label>${t("itemName")}</label><select name="stockId">${stock.map(s => `<option value="${s.id}">${esc(s.owner)} — ${esc(s.name)} (${s.qty})</option>`).join("")}</select>
        <label>${t("returnQty")}</label><input name="qty" type="number" step="0.0001" required>
        <label>${t("date")}</label><input name="at" type="date" value="${today()}">
        <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
      m.querySelector("#cx").onclick = closeModal;
      m.querySelector("#rf").onsubmit = async e => {
        e.preventDefault();
        const fd = new FormData(e.target);
        try {
          await api("/api/returns", { method: "POST", body: JSON.stringify({
            stockId: Number(fd.get("stockId")), qty: Money.parse(fd.get("qty")), at: fd.get("at")
          }) });
          closeModal(); render();
        } catch (err) { toast(err.message, true); }
      };
    };
  }

  async function pageFactoryDebt() {
    const rows = await api("/api/warehouse/factory-debt");
    shell(`<div class="card table-card"><table><thead><tr>
      <th>${t("itemName")}</th><th></th><th>${t("owner")}</th><th>${t("qty")}</th><th>${t("issuedAt")}</th>
    </tr></thead><tbody>
    ${rows.map(r => `<tr><td>${esc(r.name)}</td><td>${esc(t(r.category))}</td><td>${esc(r.owner)}</td>
      <td>${esc(r.qty)}</td><td>${esc(r.issuedAt)}</td></tr>`).join("") || `<tr><td colspan="5" class="empty">${t("empty")}</td></tr>`}
    </tbody></table></div>`);
  }

  async function pageSales() {
    const parties = await api("/api/parties");
    shell(`<div class="toolbar">
        <label>${t("customer")}</label>
        <select id="pid"><option value="">${t("all")}</option>${parties.map(p => `<option value="${p.id}">${esc(p.name)}</option>`).join("")}</select>
        <button class="btn" id="go">${t("apply")}</button>
      </div>
      <div id="box"></div>`);
    const load = async () => {
      const pid = root.querySelector("#pid").value;
      const rows = await api("/api/finished" + (pid ? "?partyId=" + pid : ""));
      root.querySelector("#box").innerHTML = `<div class="card table-card"><table><thead><tr>
        <th>${t("owner")}</th><th>${t("itemName")}</th><th>${t("qty")}</th><th></th></tr></thead>
        <tbody>${rows.map(r => `<tr><td>${esc(r.owner)}</td><td>${esc(r.name)}</td><td>${esc(r.qty)}</td>
          <td><button class="btn tiny" data-s="${r.id}">${t("sell")}</button></td></tr>`).join("") || `<tr><td colspan="4" class="empty">${t("empty")}</td></tr>`}
        </tbody></table></div>`;
      root.querySelectorAll("[data-s]").forEach(b => b.onclick = () => {
        const m = openModal(`<h3>${t("sell")}</h3><form id="sf" class="stack mt">
          <label>${t("qty")}</label><input name="qty" type="number" step="0.0001" required>
          <label>${t("date")}</label><input name="at" type="date" value="${today()}">
          <div class="row"><button class="btn">${t("save")}</button>${cancelBtn()}</div></form>`);
        m.querySelector("#cx").onclick = closeModal;
        m.querySelector("#sf").onsubmit = async e => {
          e.preventDefault();
          const fd = new FormData(e.target);
          try {
            await api("/api/finished/sell", { method: "POST", body: JSON.stringify({
              finishedId: Number(b.dataset.s), qty: Money.parse(fd.get("qty")), at: fd.get("at")
            }) });
            closeModal(); load();
          } catch (err) { toast(err.message, true); }
        };
      });
    };
    root.querySelector("#go").onclick = load;
    await load();
  }

  async function pageStats() {
    const data = await api("/api/stats?preset=month");
    const paint = (d) => {
      shell(`<div class="toolbar">
          <button class="btn ghost" data-p="week">${t("week")}</button>
          <button class="btn ghost" data-p="month">${t("monthP")}</button>
          <button class="btn ghost" data-p="year">${t("yearP")}</button>
          <input type="date" id="fr" value="${esc(d.from)}"><input type="date" id="to" value="${esc(d.to)}">
          <button class="btn" id="go">${t("custom")}</button>
        </div>
        <div class="cards">
          <div class="card click" id="drill"><div class="k">${t("total")}</div><div class="v">${esc(d.totalAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("expenses")}</div><div class="v">${esc(d.expenseAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("payroll")}</div><div class="v">${esc(d.payrollAzn)} ₼</div></div>
          <div class="card"><div class="k">${t("staff")}</div><div class="v">${esc(d.staffAzn)} ₼</div></div>
        </div>
        <p class="muted">${esc(d.from)} — ${esc(d.to)}</p>`);
      root.querySelectorAll("[data-p]").forEach(b => b.onclick = async () => paint(await api("/api/stats?preset=" + b.dataset.p)));
      root.querySelector("#go").onclick = async () => {
        paint(await api(`/api/stats?from=${root.querySelector("#fr").value}&to=${root.querySelector("#to").value}`));
      };
      root.querySelector("#drill").onclick = () => {
        openModal(`<h3>${t("drill")}</h3>
          <table><thead><tr><th>${t("date")}</th><th></th><th>${t("itemName")}</th><th>${t("total")}</th><th>${t("note")}</th></tr></thead>
          <tbody>${d.lines.map(l => `<tr><td>${esc(l.at)}</td><td>${esc(l.kind)}</td><td>${esc(l.title)}</td>
            <td class="money">${esc(l.amountAzn)}</td><td>${esc(l.note)}</td></tr>`).join("") || `<tr><td colspan="5">${t("empty")}</td></tr>`}</tbody></table>
          <div class="mt"><button class="btn ghost" id="cx">${t("close")}</button></div>`, true);
        modalRoot.querySelector("#cx").onclick = closeModal;
      };
    };
    paint(data);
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
        expenses: pageExpenses, customers: pageCustomers, warehouse: pageWarehouse,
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
