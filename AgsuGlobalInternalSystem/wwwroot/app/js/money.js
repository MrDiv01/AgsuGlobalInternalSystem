/** Qəpik mühərriki — server ilə eyni qayda: 1 AZN = 100 qəpik, AwayFromZero. */
const Money = {
  scale: 100,
  fromAzn(azn) {
    const n = Number(azn);
    if (!Number.isFinite(n)) return 0;
    return Math.sign(n) * Math.round(Math.abs(n) * this.scale);
  },
  toAzn(q) {
    return (Number(q) || 0) / this.scale;
  },
  fmt(q) {
    const v = this.toAzn(q);
    const neg = v < 0;
    const abs = Math.abs(v).toFixed(2);
    return (neg ? "-" : "") + abs.replace(/\B(?=(\d{3})+(?!\d))/g, " ") + " ₼";
  },
  fmtAzn(azn) {
    return this.fmt(this.fromAzn(azn));
  },
  lineTotal(unitAzn, qty) {
    const unitQ = this.fromAzn(unitAzn);
    const raw = unitQ * Number(qty || 0);
    return Math.sign(raw) * Math.round(Math.abs(raw));
  },
  debt(totalAzn, officialAzn, unofficialAzn) {
    return this.fromAzn(totalAzn) - this.fromAzn(officialAzn) - this.fromAzn(unofficialAzn);
  },
  parse(s) {
    if (s == null || s === "") return 0;
    const n = Number(String(s).replace(/\s/g, "").replace(",", "."));
    return Number.isFinite(n) ? n : 0;
  },
  damagePct(qty, damaged) {
    const q = this.parse(qty), d = this.parse(damaged);
    if (q <= 0) return 0;
    const raw = (d * 100) / q;
    return Math.sign(raw) * Math.round(Math.abs(raw) * 10000) / 10000;
  }
};
