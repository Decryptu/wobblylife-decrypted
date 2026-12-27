import { RoomTracker, parseArchipelagoUri, parseSpoiler } from "./tracker.js";

const STORAGE_KEY = "wobblylife_decrypted_map_v1";
const el = (id) => document.getElementById(id);

const KIND_COLORS = {
  present: "#ffb703",
  job: "#38bdf8",
  house: "#c084fc",
};

const KIND_LABELS = {
  present: "Present",
  present_milestone: "Present Milestone",
  museum_collection: "Museum Collection",
  museum_artifact: "Museum Artifact",
  job: "Job",
  mission: "Quest",
  house: "House",
  fishing: "Fishing",
  secret: "Secret",
  shop: "Shop",
};

// =========================================================================
// State
// =========================================================================
let mapData = null;
let worldsByKey = new Map();
let allKnownNames = new Set();
let activeWorldKey = "wobbly_island";
let activeKind = "all";
let progressMode = "all";
let searchQuery = "";

let isLive = false;
let liveState = {
  locations: new Set(),
  found: new Set(),
  items: new Map(),
  slotData: {},
};
let recentFoundAt = new Map(); // locationId -> timestamp ms
let manualFound = new Set(); // locationId (offline mode)
let spoilerItems = new Map(); // locationName -> item string
let playerPos = null; // { world, x, y, z, ts }
let selectedPin = null;
let hoveredPin = null;

// Terrain offscreen canvas cache per world key
const terrainCache = new Map();

// Camera state in grid coordinates (0..w, 0..h)
let cam = { cx: 140, cy: 140, scale: 2.0 };
let viewFittedForWorld = "";

// =========================================================================
// Persistence
// =========================================================================
function loadPrefs() {
  try {
    const raw = JSON.parse(localStorage.getItem(STORAGE_KEY) || "{}");
    if (raw.address) el("apAddress").value = raw.address;
    if (raw.slot) el("apSlot").value = raw.slot;
    if (Array.isArray(raw.manualFound)) {
      manualFound = new Set(raw.manualFound.map(Number));
    }
  } catch {}
}

function savePrefs() {
  try {
    localStorage.setItem(
      STORAGE_KEY,
      JSON.stringify({
        address: el("apAddress").value.trim(),
        slot: el("apSlot").value.trim(),
        manualFound: [...manualFound],
      })
    );
  } catch {}
}

// =========================================================================
// Heightmap Inflate & Topographic Terrain Renderer
// =========================================================================
async function inflateGrid(b64) {
  const bin = atob(b64);
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  const ds = new DecompressionStream("deflate");
  const writer = ds.writable.getWriter();
  writer.write(bytes);
  writer.close();
  const chunks = [];
  const reader = ds.readable.getReader();
  while (true) {
    const { done, value } = await reader.read();
    if (done) break;
    chunks.push(value);
  }
  const total = chunks.reduce((a, c) => a + c.length, 0);
  const out = new Uint8Array(total);
  let off = 0;
  for (const c of chunks) {
    out.set(c, off);
    off += c.length;
  }
  return out;
}

function lerpColor(a, b, t) {
  return [
    a[0] + (b[0] - a[0]) * t,
    a[1] + (b[1] - a[1]) * t,
    a[2] + (b[2] - a[2]) * t,
  ];
}

function islandElevationColor(norm) {
  // 0..1 above sea level -> sand, lush grass, hills, rock, snow peak
  const stops = [
    [0.0, [238, 214, 148]], // Beach sand
    [0.05, [118, 194, 92]], // Lowland grass
    [0.24, [78, 158, 76]],  // Mid green
    [0.48, [138, 156, 86]], // Highland olive
    [0.70, [145, 128, 114]], // Mountain rock
    [0.86, [235, 242, 250]], // Snow cap
    [1.0, [255, 255, 255]],
  ];
  for (let i = 1; i < stops.length; i++) {
    if (norm <= stops[i][0]) {
      const t = (norm - stops[i - 1][0]) / (stops[i][0] - stops[i - 1][0]);
      return lerpColor(stops[i - 1][1], stops[i][1], t);
    }
  }
  return stops[stops.length - 1][1];
}

function spaceElevationColor(norm) {
  const stops = [
    [0.0, [24, 34, 72]],
    [0.35, [54, 72, 148]],
    [0.70, [98, 134, 215]],
    [1.0, [196, 224, 255]],
  ];
  for (let i = 1; i < stops.length; i++) {
    if (norm <= stops[i][0]) {
      const t = (norm - stops[i - 1][0]) / (stops[i][0] - stops[i - 1][0]);
      return lerpColor(stops[i - 1][1], stops[i][1], t);
    }
  }
  return stops[stops.length - 1][1];
}

async function getTerrainCanvas(world) {
  if (terrainCache.has(world.key)) return terrainCache.get(world.key);
  const grid = await inflateGrid(world.grid);
  const { w, h, theme } = world;
  const off = document.createElement("canvas");
  off.width = w;
  off.height = h;
  const ctx = off.getContext("2d");
  const img = ctx.createImageData(w, h);
  const d = img.data;

  // Flip Z so North (+Z) is UP on screen (row 0 = max Z)
  const at = (x, z) => {
    const cx = Math.max(0, Math.min(w - 1, x));
    const cz = Math.max(0, Math.min(h - 1, z));
    return grid[cz * w + cx];
  };

  for (let py = 0; py < h; py++) {
    const gz = h - 1 - py;
    for (let px = 0; px < w; px++) {
      const v = grid[gz * w + px];
      const idx = (py * w + px) * 4;

      if (v === 0) {
        if (theme === "island") {
          // Check shallow coastal ring around land
          const near =
            at(px - 1, gz) > 0 || at(px + 1, gz) > 0 || at(px, gz - 1) > 0 || at(px, gz + 1) > 0 ||
            at(px - 2, gz) > 0 || at(px + 2, gz) > 0 || at(px, gz - 2) > 0 || at(px, gz + 2) > 0;
          if (near) {
            d[idx] = 66; d[idx + 1] = 178; d[idx + 2] = 218; d[idx + 3] = 255;
          } else {
            // Subtle ocean depth wave
            const wave = ((px + py) % 16 === 0) ? 4 : 0;
            d[idx] = 27 + wave; d[idx + 1] = 109 + wave; d[idx + 2] = 166 + wave; d[idx + 3] = 255;
          }
        } else {
          // Deep space with subtle star specks
          const hash = ((px * 73856093) ^ (py * 19349663)) & 255;
          if (hash === 7) {
            d[idx] = 180; d[idx + 1] = 200; d[idx + 2] = 255; d[idx + 3] = 255;
          } else {
            d[idx] = 11; d[idx + 1] = 14; d[idx + 2] = 30; d[idx + 3] = 255;
          }
        }
        continue;
      }

      const norm = (v - 1) / 254;
      let [r, g, b] = theme === "island" ? islandElevationColor(norm) : spaceElevationColor(norm);

      // NW directional hillshading
      const dx = (at(px + 1, gz) - at(px - 1, gz)) * 0.5;
      const dz = (at(px, gz + 1) - at(px, gz - 1)) * 0.5;
      const shade = Math.max(-0.24, Math.min(0.24, (-dx + dz) * 0.015));
      r = Math.max(0, Math.min(255, r * (1 + shade)));
      g = Math.max(0, Math.min(255, g * (1 + shade)));
      b = Math.max(0, Math.min(255, b * (1 + shade)));

      // Subtle topographic contour lines
      if (theme === "island" && v > 8 && v % 24 === 0) {
        r *= 0.86; g *= 0.86; b *= 0.86;
      }

      d[idx] = r; d[idx + 1] = g; d[idx + 2] = b; d[idx + 3] = 255;
    }
  }

  ctx.putImageData(img, 0, 0);
  terrainCache.set(world.key, off);
  return off;
}

// =========================================================================
// Coordinate Projection Helpers
// =========================================================================
function worldToGrid(world, x, z) {
  const [ox, oz, cell] = world.origin;
  const gx = (x - ox) / cell;
  const gy = world.h - (z - oz) / cell;
  return [gx, gy];
}

function gridToScreen(canvas, gx, gy) {
  const cw = canvas.clientWidth;
  const ch = canvas.clientHeight;
  return [
    (gx - cam.cx) * cam.scale + cw * 0.5,
    (gy - cam.cy) * cam.scale + ch * 0.5,
  ];
}

function screenToGrid(canvas, sx, sy) {
  const cw = canvas.clientWidth;
  const ch = canvas.clientHeight;
  return [
    (sx - cw * 0.5) / cam.scale + cam.cx,
    (sy - ch * 0.5) / cam.scale + cam.cy,
  ];
}

function fitCameraToWorld(world) {
  const canvas = el("mapCanvas");
  const cw = Math.max(300, canvas.clientWidth);
  const ch = Math.max(300, canvas.clientHeight);
  cam.cx = world.w * 0.5;
  cam.cy = world.h * 0.5;
  cam.scale = Math.min(cw / world.w, ch / world.h) * 0.94;
  viewFittedForWorld = world.key;
}

// =========================================================================
// Location Visibility & Status Helpers
// =========================================================================
function isLocationActiveInSeed(loc) {
  if (!isLive || liveState.locations.size === 0) return true;
  return liveState.locations.has(loc.id);
}

function isLocationFound(loc) {
  if (isLive) return liveState.found.has(loc.id);
  return manualFound.has(loc.id);
}

function getLocationItemLabel(loc) {
  if (isLive && liveState.items.has(loc.id)) return liveState.items.get(loc.id);
  if (spoilerItems.has(loc.name)) return spoilerItems.get(loc.name);
  return "";
}

function matchesFilters(loc) {
  if (!isLocationActiveInSeed(loc)) return false;
  if (activeKind !== "all" && loc.kind !== activeKind) return false;
  const found = isLocationFound(loc);
  if (progressMode === "remaining" && found) return false;
  if (progressMode === "found" && !found) return false;
  if (searchQuery) {
    const q = searchQuery.toLowerCase();
    const item = getLocationItemLabel(loc).toLowerCase();
    if (
      !loc.name.toLowerCase().includes(q) &&
      !loc.region.toLowerCase().includes(q) &&
      !item.includes(q)
    ) {
      return false;
    }
  }
  return true;
}

// =========================================================================
// Rendering
// =========================================================================
let animRaf = 0;

function requestDraw() {
  if (animRaf) return;
  animRaf = requestAnimationFrame(() => {
    animRaf = 0;
    drawMap();
  });
}

async function drawMap() {
  const world = worldsByKey.get(activeWorldKey);
  if (!world) return;
  const canvas = el("mapCanvas");
  const dpr = window.devicePixelRatio || 1;
  const cw = Math.max(1, canvas.clientWidth);
  const ch = Math.max(1, canvas.clientHeight);
  if (canvas.width !== Math.round(cw * dpr) || canvas.height !== Math.round(ch * dpr)) {
    canvas.width = Math.round(cw * dpr);
    canvas.height = Math.round(ch * dpr);
  }
  if (viewFittedForWorld !== world.key) {
    fitCameraToWorld(world);
  }

  const terrain = await getTerrainCanvas(world);
  const ctx = canvas.getContext("2d");
  ctx.save();
  ctx.scale(dpr, dpr);

  ctx.fillStyle = world.theme === "island" ? "#1b6da6" : "#0b0e1e";
  ctx.fillRect(0, 0, cw, ch);

  // Draw terrain canvas
  const [x0, y0] = gridToScreen(canvas, 0, 0);
  const [x1, y1] = gridToScreen(canvas, world.w, world.h);
  ctx.imageSmoothingEnabled = cam.scale < 5;
  ctx.drawImage(terrain, x0, y0, x1 - x0, y1 - y0);

  // Draw pins (unfound on top of found; selected/hovered on very top)
  const visiblePins = world.locations.filter(matchesFilters);
  el("worldRemainingCount").textContent = String(visiblePins.length);
  el("worldRemainingLabel").textContent = progressMode === "remaining" ? "Remaining Pins" : "Pins Shown";

  const now = Date.now();
  let needsPulse = false;
  const pinRadius = Math.max(4.5, Math.min(9.5, 4.2 + Math.sqrt(cam.scale) * 1.15));

  const ordered = [...visiblePins].sort((a, b) => {
    const fa = isLocationFound(a) ? 0 : 1;
    const fb = isLocationFound(b) ? 0 : 1;
    return fa - fb;
  });

  for (const loc of ordered) {
    const [gx, gy] = worldToGrid(world, loc.x, loc.z);
    const [sx, sy] = gridToScreen(canvas, gx, gy);
    if (sx < -20 || sx > cw + 20 || sy < -20 || sy > ch + 20) continue;

    const found = isLocationFound(loc);
    const isSelected = selectedPin && selectedPin.id === loc.id;
    const isHovered = hoveredPin && hoveredPin.id === loc.id;
    const r = isSelected || isHovered ? pinRadius * 1.35 : pinRadius;

    // Recent-find pulse ring (60s)
    const foundAt = recentFoundAt.get(loc.id);
    if (foundAt && now - foundAt < 60000) {
      needsPulse = true;
      const phase = ((now - foundAt) % 1200) / 1200;
      ctx.beginPath();
      ctx.arc(sx, sy, r + phase * 14, 0, Math.PI * 2);
      ctx.strokeStyle = `rgba(255, 77, 109, ${1 - phase})`;
      ctx.lineWidth = 2.5;
      ctx.stroke();
    }

    ctx.beginPath();
    if (loc.kind === "house") {
      // Diamond pin for Houses
      ctx.moveTo(sx, sy - r);
      ctx.lineTo(sx + r, sy);
      ctx.lineTo(sx, sy + r);
      ctx.lineTo(sx - r, sy);
      ctx.closePath();
    } else if (loc.kind === "job") {
      // Rounded square for Jobs
      ctx.rect(sx - r * 0.85, sy - r * 0.85, r * 1.7, r * 1.7);
    } else {
      // Circle for Presents
      ctx.arc(sx, sy, r, 0, Math.PI * 2);
    }

    ctx.fillStyle = found ? "#52d65b" : (KIND_COLORS[loc.kind] || "#ffb703");
    ctx.globalAlpha = found ? 0.72 : 1.0;
    ctx.fill();
    ctx.globalAlpha = 1.0;
    ctx.lineWidth = isSelected || isHovered ? 2.6 : 1.7;
    ctx.strokeStyle = isSelected || isHovered ? "#faf089" : "#140d05";
    ctx.stroke();
  }

  // Draw live player marker if connected and in this world
  if (playerPos && playerPos.world === world.key) {
    needsPulse = true;
    const [gx, gy] = worldToGrid(world, playerPos.x, playerPos.z);
    const [sx, sy] = gridToScreen(canvas, gx, gy);
    const pulse = (now % 1500) / 1500;

    ctx.beginPath();
    ctx.arc(sx, sy, 8 + pulse * 14, 0, Math.PI * 2);
    ctx.strokeStyle = `rgba(255, 77, 109, ${0.9 * (1 - pulse)})`;
    ctx.lineWidth = 2.5;
    ctx.stroke();

    ctx.beginPath();
    ctx.arc(sx, sy, 7.5, 0, Math.PI * 2);
    ctx.fillStyle = "#ff4d6d";
    ctx.fill();
    ctx.lineWidth = 2.5;
    ctx.strokeStyle = "#ffffff";
    ctx.stroke();
  }

  ctx.restore();

  if (needsPulse) {
    setTimeout(requestDraw, 60);
  }
}

// =========================================================================
// Counters, Seed Summary & Unplaced List
// =========================================================================
function updateAllUI() {
  if (!mapData) return;

  let totalActive = 0;
  let totalFound = 0;

  for (const w of mapData.worlds) {
    const activeLocs = w.locations.filter(isLocationActiveInSeed);
    const foundLocs = activeLocs.filter(isLocationFound);
    const tabEl = w.key === "wobbly_island" ? el("tabCountIsland") : el("tabCountSpace");
    if (tabEl) tabEl.textContent = `(${foundLocs.length}/${activeLocs.length})`;
    totalActive += activeLocs.length;
    totalFound += foundLocs.length;
  }

  const activeUnplaced = mapData.unplaced.filter(isLocationActiveInSeed);
  const foundUnplaced = activeUnplaced.filter(isLocationFound);
  totalActive += activeUnplaced.length;
  totalFound += foundUnplaced.length;

  el("overallProgressText").textContent = `${totalFound} / ${totalActive}`;
  const pct = totalActive > 0 ? Math.round((totalFound / totalActive) * 100) : 0;
  el("overallProgressFill").style.width = `${pct}%`;

  renderSeedPills();
  renderInspector();
  renderUnplacedList();
  requestDraw();
}

function renderSeedPills() {
  const wrap = el("seedPills");
  const sd = liveState.slotData;
  if (!isLive || !sd || Object.keys(sd).length === 0) {
    wrap.hidden = true;
    return;
  }
  const pills = [];
  if (sd.goal) pills.push(`Goal: ${sd.goal}`);
  if (sd.include_space !== undefined) pills.push(sd.include_space ? "Space: ON" : "Space: OFF");
  if (sd.presents_mode) pills.push(`Presents: ${sd.presents_mode}`);
  if (sd.museum_mode) pills.push(`Museum: ${sd.museum_mode}`);
  if (sd.jobs_mode) pills.push(`Jobs: ${sd.jobs_mode}`);
  if (sd.houses_mode) pills.push(`Houses: ${sd.houses_mode}`);
  if (sd.death_link) pills.push(`DeathLink (${sd.death_link_mode || "respawn"})`);
  if (sd.energy_link) pills.push("EnergyLink");

  wrap.innerHTML = pills.map((p) => `<span class="seed-pill">${escapeHtml(p)}</span>`).join("");
  wrap.hidden = pills.length === 0;
}

function renderInspector() {
  const box = el("pinInspector");
  if (!selectedPin) {
    box.hidden = true;
    return;
  }
  const found = isLocationFound(selectedPin);
  const item = getLocationItemLabel(selectedPin);
  el("inspTitle").textContent = selectedPin.name;
  el("inspMeta").textContent =
    `${KIND_LABELS[selectedPin.kind] || selectedPin.kind} · ${selectedPin.region} · ` +
    `Coords (${selectedPin.x}, ${selectedPin.y}, ${selectedPin.z}) · ${found ? "Found" : "Remaining"}`;
  el("inspItem").textContent = item ? `Item: ${item}` : "";
  const btn = el("inspToggleBtn");
  btn.hidden = isLive;
  btn.textContent = found ? "Mark Unfound" : "Mark Found";
  box.hidden = false;
}

function renderUnplacedList() {
  const list = el("unplacedList");
  const filtered = mapData.unplaced.filter((loc) => {
    if (loc.world !== activeWorldKey) return false;
    if (!isLocationActiveInSeed(loc)) return false;
    const found = isLocationFound(loc);
    if (progressMode === "remaining" && found) return false;
    if (progressMode === "found" && !found) return false;
    if (searchQuery) {
      const q = searchQuery.toLowerCase();
      const item = getLocationItemLabel(loc).toLowerCase();
      if (!loc.name.toLowerCase().includes(q) && !loc.region.toLowerCase().includes(q) && !item.includes(q)) {
        return false;
      }
    }
    return true;
  });

  el("unplacedCount").textContent = String(filtered.length);
  list.innerHTML = "";

  for (const loc of filtered) {
    const found = isLocationFound(loc);
    const item = getLocationItemLabel(loc);
    const label = document.createElement("label");
    label.className = "unplaced-row" + (found ? " is-found" : "");

    const cb = document.createElement("input");
    cb.type = "checkbox";
    cb.checked = found;
    cb.disabled = isLive;
    cb.addEventListener("change", () => {
      if (isLive) return;
      if (cb.checked) manualFound.add(loc.id);
      else manualFound.delete(loc.id);
      savePrefs();
      updateAllUI();
    });

    const body = document.createElement("span");
    body.innerHTML =
      `<span class="u-name">${escapeHtml(loc.name)}</span>` +
      `<span class="u-sub">${escapeHtml(KIND_LABELS[loc.kind] || loc.kind)} · ${escapeHtml(loc.region)}</span>` +
      (item ? `<span class="u-item">${escapeHtml(item)}</span>` : "");

    label.appendChild(cb);
    label.appendChild(body);
    list.appendChild(label);
  }
}

function escapeHtml(s) {
  return String(s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
}

// =========================================================================
// Hit Testing, Pan & Zoom
// =========================================================================
function findPinAt(canvas, sx, sy) {
  const world = worldsByKey.get(activeWorldKey);
  if (!world) return null;
  const visible = world.locations.filter(matchesFilters);
  let best = null;
  let bestDist = 15;
  for (const loc of visible) {
    const [gx, gy] = worldToGrid(world, loc.x, loc.z);
    const [px, py] = gridToScreen(canvas, gx, gy);
    const d = Math.hypot(px - sx, py - sy);
    if (d < bestDist) {
      bestDist = d;
      best = loc;
    }
  }
  return best;
}

function updateTooltip(canvas, pin, sx, sy) {
  const tt = el("mapTooltip");
  if (!pin) {
    tt.hidden = true;
    return;
  }
  const found = isLocationFound(pin);
  const item = getLocationItemLabel(pin);
  tt.innerHTML =
    `<strong>${escapeHtml(pin.name)}</strong>` +
    `<div class="tt-meta">${escapeHtml(KIND_LABELS[pin.kind] || pin.kind)} · ${escapeHtml(pin.region)} · ${found ? "Found ✓" : "Remaining"}</div>` +
    (item ? `<div class="tt-item">${escapeHtml(item)}</div>` : "");
  tt.hidden = false;
  const x = Math.min(canvas.clientWidth - 280, Math.max(8, sx + 14));
  const y = Math.min(canvas.clientHeight - 80, Math.max(8, sy - 10));
  tt.style.left = `${x}px`;
  tt.style.top = `${y}px`;
}

function setupMapInteraction() {
  const canvas = el("mapCanvas");
  let dragging = false;
  let moved = false;
  let lastX = 0;
  let lastY = 0;
  let pointers = new Map();
  let pinchDist = 0;

  function zoomAt(sx, sy, factor) {
    const [gx, gy] = screenToGrid(canvas, sx, sy);
    cam.scale = Math.max(0.8, Math.min(24, cam.scale * factor));
    const [gx2, gy2] = screenToGrid(canvas, sx, sy);
    cam.cx += gx - gx2;
    cam.cy += gy - gy2;
    requestDraw();
  }

  canvas.addEventListener("wheel", (e) => {
    e.preventDefault();
    const rect = canvas.getBoundingClientRect();
    const factor = e.deltaY < 0 ? 1.18 : 1 / 1.18;
    zoomAt(e.clientX - rect.left, e.clientY - rect.top, factor);
  }, { passive: false });

  canvas.addEventListener("pointerdown", (e) => {
    canvas.setPointerCapture(e.pointerId);
    pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (pointers.size === 1) {
      dragging = true;
      moved = false;
      lastX = e.clientX;
      lastY = e.clientY;
      canvas.classList.add("is-dragging");
    } else if (pointers.size === 2) {
      const [a, b] = [...pointers.values()];
      pinchDist = Math.hypot(a.x - b.x, a.y - b.y);
    }
  });

  canvas.addEventListener("pointermove", (e) => {
    const rect = canvas.getBoundingClientRect();
    const sx = e.clientX - rect.left;
    const sy = e.clientY - rect.top;

    if (pointers.has(e.pointerId)) {
      pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    }

    if (pointers.size === 2) {
      const [a, b] = [...pointers.values()];
      const dist = Math.hypot(a.x - b.x, a.y - b.y);
      if (pinchDist > 0 && dist > 0) {
        const midX = (a.x + b.x) * 0.5 - rect.left;
        const midY = (a.y + b.y) * 0.5 - rect.top;
        zoomAt(midX, midY, dist / pinchDist);
      }
      pinchDist = dist;
      moved = true;
      return;
    }

    if (dragging) {
      const dx = e.clientX - lastX;
      const dy = e.clientY - lastY;
      if (Math.abs(dx) > 2 || Math.abs(dy) > 2) moved = true;
      cam.cx -= dx / cam.scale;
      cam.cy -= dy / cam.scale;
      lastX = e.clientX;
      lastY = e.clientY;
      requestDraw();
      return;
    }

    const hit = findPinAt(canvas, sx, sy);
    if (hit !== hoveredPin) {
      hoveredPin = hit;
      requestDraw();
    }
    updateTooltip(canvas, hit, sx, sy);
  });

  canvas.addEventListener("pointerup", (e) => {
    pointers.delete(e.pointerId);
    if (pointers.size < 2) pinchDist = 0;
    if (dragging && pointers.size === 0) {
      dragging = false;
      canvas.classList.remove("is-dragging");
      if (!moved) {
        const rect = canvas.getBoundingClientRect();
        const hit = findPinAt(canvas, e.clientX - rect.left, e.clientY - rect.top);
        selectedPin = hit;
        renderInspector();
        requestDraw();
      }
    }
  });

  canvas.addEventListener("pointerleave", () => {
    hoveredPin = null;
    el("mapTooltip").hidden = true;
    requestDraw();
  });

  el("zoomInBtn").addEventListener("click", () => {
    zoomAt(canvas.clientWidth * 0.5, canvas.clientHeight * 0.5, 1.3);
  });
  el("zoomOutBtn").addEventListener("click", () => {
    zoomAt(canvas.clientWidth * 0.5, canvas.clientHeight * 0.5, 1 / 1.3);
  });
  el("resetViewBtn").addEventListener("click", () => {
    const world = worldsByKey.get(activeWorldKey);
    if (world) {
      fitCameraToWorld(world);
      requestDraw();
    }
  });

  window.addEventListener("resize", () => requestDraw());
}

// =========================================================================
// Live Archipelago Room Connection
// =========================================================================
const tracker = new RoomTracker(
  { game: "Wobbly Life", minimumArchipelago: "0.6.8" },
  {
    onStatus(state, message) {
      const dot = el("statusDot");
      dot.className = "status-dot";
      if (state === "connected") dot.classList.add("is-connected");
      else if (state === "connecting" || state === "retrying") dot.classList.add("is-connecting");
      el("statusText").textContent = message;

      const connected = state === "connected" || state === "connecting" || state === "retrying";
      el("disconnectBtn").hidden = !connected;
      if (state === "closed" || state === "error") {
        isLive = false;
        playerPos = null;
        el("playerLegend").hidden = true;
        updateAllUI();
      }
    },
    onChange(state) {
      isLive = true;
      liveState = state;
      const now = Date.now();
      for (const id of state.recent || []) {
        recentFoundAt.set(id, now);
      }
      updateAllUI();
    },
    onPlayerPos(pos) {
      playerPos = pos;
      el("playerLegend").hidden = !pos;
      requestDraw();
    },
  }
);

function setWorld(key) {
  if (!worldsByKey.has(key)) return;
  activeWorldKey = key;
  selectedPin = null;
  document.querySelectorAll("[data-map-world]").forEach((btn) => {
    const active = btn.dataset.mapWorld === key;
    btn.classList.toggle("is-active", active);
    btn.setAttribute("aria-selected", String(active));
  });
  const world = worldsByKey.get(key);
  el("map-heading").textContent = `${world.name} Topographic Map`;
  el("mapStageWrap").classList.toggle("is-space", key === "space");
  fitCameraToWorld(world);
  updateAllUI();
}

// =========================================================================
// Init
// =========================================================================
async function init() {
  loadPrefs();

  const res = await fetch("./data/map.json");
  mapData = await res.json();
  for (const w of mapData.worlds) {
    worldsByKey.set(w.key, w);
    for (const loc of w.locations) allKnownNames.add(loc.name);
  }
  for (const loc of mapData.unplaced) allKnownNames.add(loc.name);

  setupMapInteraction();

  // World tabs
  document.querySelectorAll("[data-map-world]").forEach((btn) => {
    btn.addEventListener("click", () => setWorld(btn.dataset.mapWorld));
  });

  // Category chips
  document.querySelectorAll("[data-kind]").forEach((btn) => {
    btn.addEventListener("click", () => {
      activeKind = btn.dataset.kind;
      document.querySelectorAll("[data-kind]").forEach((b) => b.classList.toggle("is-active", b === btn));
      requestDraw();
    });
  });

  // Progress filter & search
  el("progressFilter").addEventListener("change", (e) => {
    progressMode = e.target.value;
    updateAllUI();
  });
  el("mapSearch").addEventListener("input", (e) => {
    searchQuery = e.target.value.trim();
    updateAllUI();
  });

  // Inspector manual toggle
  el("inspToggleBtn").addEventListener("click", () => {
    if (!selectedPin || isLive) return;
    if (manualFound.has(selectedPin.id)) manualFound.delete(selectedPin.id);
    else manualFound.add(selectedPin.id);
    savePrefs();
    updateAllUI();
  });

  // Clear manual checks
  el("clearManualBtn").addEventListener("click", () => {
    manualFound.clear();
    savePrefs();
    updateAllUI();
  });

  // Paste archipelago:// URI auto-fill
  el("apAddress").addEventListener("input", () => {
    const parsed = parseArchipelagoUri(el("apAddress").value);
    if (parsed) {
      el("apAddress").value = parsed.address;
      if (parsed.slot) el("apSlot").value = parsed.slot;
      if (parsed.password) el("apPassword").value = parsed.password;
    }
  });

  // Connect / Disconnect
  el("connectForm").addEventListener("submit", (e) => {
    e.preventDefault();
    const addr = el("apAddress").value.trim();
    const slot = el("apSlot").value.trim();
    const pass = el("apPassword").value;
    savePrefs();
    try {
      tracker.connect(addr, slot, pass, location.protocol === "https:");
    } catch (err) {
      el("statusDot").className = "status-dot";
      el("statusText").textContent = err.message || "Invalid connection details.";
    }
  });

  el("disconnectBtn").addEventListener("click", () => {
    tracker.disconnect(true);
  });

  // Spoiler.txt upload
  el("spoilerFile").addEventListener("change", async (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const text = await file.text();
    const byPlayer = parseSpoiler(text, allKnownNames);
    if (byPlayer.size === 0) {
      el("statusText").textContent = "No Wobbly Life locations found in that spoiler file.";
      return;
    }
    const slotHint = el("apSlot").value.trim();
    const chosen = byPlayer.get(slotHint) || byPlayer.values().next().value;
    spoilerItems = chosen;
    el("statusText").textContent = `Loaded spoiler log (${chosen.size} locations).`;
    updateAllUI();
  });

  setWorld("wobbly_island");
}

init().catch((err) => {
  console.error(err);
  el("statusText").textContent = "Failed to load map data.";
});
