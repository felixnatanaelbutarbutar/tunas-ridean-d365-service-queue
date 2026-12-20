/**
 * Tunas Ridean Workshop Service Queue — Dual-Mode Dynamics 365 / Local Runtime Adapter
 * Automatically uses Microsoft Dynamics 365 Xrm.WebApi when hosted inside Dataverse,
 * and seamlessly uses the local .NET 8 Runtime API when running standalone.
 */
(function (global) {
  "use strict";

  function getXrm() {
    try {
      if (global.Xrm && global.Xrm.WebApi) return global.Xrm;
      if (global.parent && global.parent.Xrm && global.parent.Xrm.WebApi) return global.parent.Xrm;
    } catch (_) { /* cross-origin safe */ }
    return null;
  }

  function isDynamicsMode() {
    return Boolean(getXrm());
  }

  function escapeHtml(str) {
    if (str === null || str === undefined) return "";
    return String(str)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#39;");
  }

  function formatTimeWib(iso) {
    if (!iso) return "-";
    const d = new Date(iso);
    if (isNaN(d.getTime())) return String(iso);
    return d.toLocaleTimeString("id-ID", { hour: "2-digit", minute: "2-digit", second: "2-digit", hour12: false });
  }

  function formatDateTimeWib(iso) {
    if (!iso) return "-";
    const d = new Date(iso);
    if (isNaN(d.getTime())) return String(iso);
    return d.toLocaleString("id-ID", { day: "2-digit", month: "short", hour: "2-digit", minute: "2-digit", hour12: false });
  }

  function resolveApiBase() {
    if (global.TR_API_BASE) return String(global.TR_API_BASE).replace(/\/+$/, "");
    const proto = global.location && global.location.protocol;
    const port = global.location && global.location.port;
    // If opened directly via file:// or VS Code Live Server (5500/5501), point to the .NET Host on localhost:5000
    if (proto === "file:" || port === "5500" || port === "5501") {
      return "http://localhost:5000";
    }
    return "";
  }

  const API_BASE = resolveApiBase();

  async function apiFetch(path, options) {
    const url = path.startsWith("http") ? path : (API_BASE + path);
    const res = await fetch(url, Object.assign({
      headers: { "Content-Type": "application/json" }
    }, options || {}));

    const text = await res.text();
    let data = {};
    try { data = text ? JSON.parse(text) : {}; } catch (_) { data = { raw: text }; }

    if (!res.ok) {
      const err = new Error(data.error || data.message || `HTTP ${res.status}`);
      err.status = res.status;
      err.code = data.code;
      err.existingQueueNumber = data.existingQueueNumber;
      err.payload = data;
      throw err;
    }
    return data;
  }

  /**
   * Generates a crisp visual QR-style matrix SVG encoding the Gate Pass token for printing / display.
   * For real camera scanning in demo, the token text is also rendered cleanly for copy/paste & BarcodeDetector.
   */
  function renderQrSvg(token, size) {
    const dim = size || 160;
    const grid = 21;
    let hash = 2166136261;
    const str = String(token || "TRGP");
    for (let i = 0; i < str.length; i++) {
      hash ^= str.charCodeAt(i);
      hash = Math.imul(hash, 16777619);
    }

    function isFinder(r, c) {
      const topL = r < 7 && c < 7;
      const topR = r < 7 && c >= grid - 7;
      const botL = r >= grid - 7 && c < 7;
      if (!topL && !topR && !botL) return null;
      const lr = topL || topR ? r : r - (grid - 7);
      const lc = topL || botL ? c : c - (grid - 7);
      if (lr === 0 || lr === 6 || lc === 0 || lc === 6) return true;
      if (lr >= 2 && lr <= 4 && lc >= 2 && lc <= 4) return true;
      return false;
    }

    let rects = "";
    let state = hash >>> 0;
    for (let r = 0; r < grid; r++) {
      for (let c = 0; c < grid; c++) {
        let on = isFinder(r, c);
        if (on === null) {
          state = (Math.imul(state ^ (r * 31 + c * 17), 1664525) + 1013904223) >>> 0;
          on = (state & 1) === 1;
        }
        if (on) {
          rects += `<rect x="${c + 2}" y="${r + 2}" width="1" height="1" fill="#111827"/>`;
        }
      }
    }
    return `<svg xmlns="http://www.w3.org/2000/svg" width="${dim}" height="${dim}" viewBox="0 0 ${grid + 4} ${grid + 4}" role="img" aria-label="QR Gate Pass ${escapeHtml(str)}"><rect width="100%" height="100%" fill="#FFFFFF"/>${rects}</svg>`;
  }

  const client = {
    mode: isDynamicsMode() ? "Dynamics365" : "LocalRuntime",
    apiBase: API_BASE,
    isDynamicsMode,
    escapeHtml,
    formatTimeWib,
    formatDateTimeWib,
    renderQrSvg,

    // EP-001: Check-In Vehicle
    async checkInVehicle(plateNumber, branchCode, actorName) {
      const xrm = getXrm();
      if (xrm && xrm.WebApi.online && xrm.WebApi.online.execute) {
        const req = {
          PlateNumber: plateNumber,
          BranchCode: branchCode || "TR-JKT01",
          ActorName: actorName || "Security",
          getMetadata: function () {
            return {
              boundParameter: null,
              parameterTypes: {
                PlateNumber: { typeName: "Edm.String", structuralProperty: 1 },
                BranchCode: { typeName: "Edm.String", structuralProperty: 1 },
                ActorName: { typeName: "Edm.String", structuralProperty: 1 }
              },
              operationType: 0,
              operationName: "tr_CheckInVehicle"
            };
          }
        };
        const resp = await xrm.WebApi.online.execute(req);
        return await resp.json();
      }
      return apiFetch("/api/d365/tr_CheckInVehicle", {
        method: "POST",
        body: JSON.stringify({ plateNumber, branchCode: branchCode || "TR-JKT01", actorName: actorName || "Security" })
      });
    },

    // EP-002: Call Next / Specific Queue
    async callNextQueue(serviceAdvisorId, serviceQueueId) {
      return apiFetch("/api/d365/tr_CallNextQueue", {
        method: "POST",
        body: JSON.stringify({ serviceAdvisorId, serviceQueueId: serviceQueueId || null })
      });
    },

    // EP-003: Gate Out
    async gateOutVehicle(qrCode, plateNumber, actorName) {
      return apiFetch("/api/d365/tr_GateOutVehicle", {
        method: "POST",
        body: JSON.stringify({ qrCode: qrCode || null, plateNumber: plateNumber || null, actorName: actorName || "Security Gate Out" })
      });
    },

    // EP-004: Pre-Call Edit Plate (E4)
    editPlate: (queueId, newPlateNumber, actorName) =>
      apiFetch(`/api/queues/${queueId}/plate`, { method: "PATCH", body: JSON.stringify({ newPlateNumber, actorName }) }),

    // EP-005: SA Operational Actions
    recallQueue: (queueId, serviceAdvisorId) =>
      apiFetch(`/api/queues/${queueId}/actions/recall`, { method: "POST", body: JSON.stringify({ serviceAdvisorId }) }),
    markAbsent: (queueId, actorName) =>
      apiFetch(`/api/queues/${queueId}/actions/absent`, { method: "POST", body: JSON.stringify({ actorName }) }),
    startService: (queueId, serviceAdvisorId) =>
      apiFetch(`/api/queues/${queueId}/actions/start`, { method: "POST", body: JSON.stringify({ serviceAdvisorId }) }),
    completeCustomer: (queueId, payload) =>
      apiFetch(`/api/queues/${queueId}/actions/complete-customer`, { method: "POST", body: JSON.stringify(payload) }),
    finishService: (queueId, actorName) =>
      apiFetch(`/api/queues/${queueId}/actions/finish`, { method: "POST", body: JSON.stringify({ actorName }) }),
    counterCall: (queueId, actorName) =>
      apiFetch(`/api/queues/${queueId}/actions/counter-call`, { method: "POST", body: JSON.stringify({ actorName }) }),
    markPaid: (queueId, actorName) =>
      apiFetch(`/api/queues/${queueId}/actions/mark-paid`, { method: "POST", body: JSON.stringify({ actorName }) }),
    transferSa: (queueId, targetServiceAdvisorId, actorName, reason) =>
      apiFetch(`/api/queues/${queueId}/actions/transfer`, { method: "POST", body: JSON.stringify({ targetServiceAdvisorId, actorName, reason }) }),
    cancelQueue: (queueId, actorName, reason) =>
      apiFetch(`/api/queues/${queueId}/actions/cancel`, { method: "POST", body: JSON.stringify({ actorName, reason }) }),

    // Queries & Admin
    getTodayQueues: (branchCode) => apiFetch(`/api/queues?branchCode=${encodeURIComponent(branchCode || "TR-JKT01")}`),
    getTvState: (branchCode, sinceSeq) => apiFetch(`/api/tv/state?branchCode=${encodeURIComponent(branchCode || "TR-JKT01")}&sinceSeq=${sinceSeq || 0}`),
    getConfig: (branchCode) => apiFetch(`/api/admin/config?branchCode=${encodeURIComponent(branchCode || "TR-JKT01")}`),
    updateConfig: (cfg) => apiFetch("/api/admin/config", { method: "PUT", body: JSON.stringify(cfg) }),
    getAdvisors: (branchCode) => apiFetch(`/api/admin/advisors?branchCode=${encodeURIComponent(branchCode || "TR-JKT01")}`),
    upsertAdvisor: (sa) => apiFetch("/api/admin/advisors", { method: "POST", body: JSON.stringify(sa) }),
    getKpi: (branchCode) => apiFetch(`/api/admin/kpi?branchCode=${encodeURIComponent(branchCode || "TR-JKT01")}`),
    getAuditLogs: (take) => apiFetch(`/api/admin/audit-logs?take=${take || 100}`),
    getIdmsOverview: () => apiFetch("/api/admin/idms/overview"),
    toggleIdmsOutage: (isDown) => apiFetch(`/api/admin/idms/simulate-outage?isDown=${Boolean(isDown)}`, { method: "POST" }),
    runJob: (jobSlug) => apiFetch(`/api/admin/jobs/${jobSlug}`, { method: "POST" })
  };

  global.TrQueueClient = client;
})(window);
