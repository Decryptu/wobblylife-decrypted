(function () {
  const STORAGE_KEY = "wobblylife_decrypted_hub_v2";

  const el = (id) => document.getElementById(id);

  // =========================================================================
  // 1. Playful Wobbly Citizen ID Boop Easter Egg
  // =========================================================================
  const QUIPS = [
    "Press F8 in-game to connect!",
    "Vanilla saves are 100% isolated!",
    "Warning: Ragdoll Traps may occur.",
    "Certified Helicopter Crasher",
    "171 presents are hiding out there...",
    "Don't forget your Space License!"
  ];
  let quipIndex = 0;
  const boopCard = el("boopCard");
  const citizenQuip = el("citizenQuip");
  if (boopCard && citizenQuip) {
    boopCard.addEventListener("click", () => {
      boopCard.classList.remove("is-wobbling");
      void boopCard.offsetWidth;
      boopCard.classList.add("is-wobbling");
      quipIndex = (quipIndex + 1) % QUIPS.length;
      citizenQuip.textContent = QUIPS[quipIndex];
    });
  }

  // =========================================================================
  // 2. Interactive Setup Clipboard (Role-aware + Persistent)
  // =========================================================================
  const ALL_STEPS = [
    {
      id: "bepinex",
      roles: ["join", "host", "solo"],
      title: "Install BepInEx 5 x64 into your Steam Wobbly Life folder",
      note: "Extract BepInEx 5.x (x64) next to Wobbly Life.exe and launch once to generate BepInEx/plugins/."
    },
    {
      id: "plugin",
      roles: ["join", "host", "solo"],
      title: "Install WobblyLifeDecrypted-plugin-1.1.0.zip",
      note: "Extract into BepInEx/plugins/WobblyLifeDecrypted/ so WobblyLifeDecrypted.dll, Archipelago.MultiClient.Net.dll, and websocket-sharp.dll sit together."
    },
    {
      id: "apworld",
      roles: ["host", "solo"],
      title: "Copy wobbly_life.apworld into Archipelago custom_worlds/",
      note: "Requires Archipelago 0.6.8 or newer. Restart the Archipelago Launcher after copying."
    },
    {
      id: "yaml",
      roles: ["join", "host", "solo"],
      title: "Generate your player .yaml on the Job Board below",
      note: "Send it to your host (or place it in Archipelago/Players/ if you are generating the seed)."
    },
    {
      id: "roll",
      roles: ["host", "solo"],
      title: "Generate & host the Archipelago room",
      note: "Run Generate in Archipelago Launcher, then host locally or upload the output .zip to archipelago.gg."
    },
    {
      id: "tracker",
      roles: ["tracker"],
      title: "Load wobbly_life_tracker-1.1.0.zip in PopTracker (Optional)",
      note: "Drop the zip into PopTracker/packs/, open the pack, and connect its AP icon to your room for live map auto-tracking."
    },
    {
      id: "connect",
      roles: ["join", "host", "solo"],
      title: "Launch Wobbly Life, press F8 on the Main Menu, and connect",
      note: "Enter Host, Port, Slot Name, and Password. Your isolated AP save activates automatically before you load into Wobbly Island!"
    }
  ];

  function loadState() {
    try {
      const parsed = JSON.parse(localStorage.getItem(STORAGE_KEY) || "{}");
      return {
        role: parsed.role || "join",
        useTracker: Boolean(parsed.useTracker),
        done: parsed.done && typeof parsed.done === "object" ? parsed.done : {}
      };
    } catch (_) {
      return { role: "join", useTracker: false, done: {} };
    }
  }

  function saveState(state) {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    } catch (_) {}
  }

  const setupState = loadState();
  const roleInputs = Array.from(document.querySelectorAll('input[name="setupRole"]'));
  const trackerToggle = el("setupUseTracker");
  const stepsList = el("setupStepsList");
  const progressText = el("setupProgressText");
  const progressFill = el("setupProgressFill");

  roleInputs.forEach((input) => {
    input.checked = input.value === setupState.role;
    input.addEventListener("change", () => {
      if (input.checked) {
        setupState.role = input.value;
        saveState(setupState);
        renderSetupSteps();
      }
    });
  });

  if (trackerToggle) {
    trackerToggle.checked = setupState.useTracker;
    trackerToggle.addEventListener("change", () => {
      setupState.useTracker = trackerToggle.checked;
      saveState(setupState);
      renderSetupSteps();
    });
  }

  function renderSetupSteps() {
    if (!stepsList) return;
    const active = ALL_STEPS.filter(
      (step) => step.roles.includes(setupState.role) || (setupState.useTracker && step.roles.includes("tracker"))
    );

    stepsList.innerHTML = "";
    let doneCount = 0;

    active.forEach((step, idx) => {
      const isDone = Boolean(setupState.done[step.id]);
      if (isDone) doneCount++;

      const li = document.createElement("li");
      const label = document.createElement("label");
      label.className = "setup-step" + (isDone ? " is-done" : "");

      const cb = document.createElement("input");
      cb.type = "checkbox";
      cb.checked = isDone;
      cb.addEventListener("change", () => {
        setupState.done[step.id] = cb.checked;
        saveState(setupState);
        renderSetupSteps();
      });

      const num = document.createElement("span");
      num.className = "step-num";
      num.textContent = isDone ? "✓" : String(idx + 1);

      const body = document.createElement("span");
      body.className = "step-body";

      const title = document.createElement("span");
      title.className = "step-title";
      title.textContent = step.title;

      const note = document.createElement("span");
      note.className = "step-note";
      note.textContent = step.note;

      body.appendChild(title);
      body.appendChild(note);
      label.appendChild(cb);
      label.appendChild(num);
      label.appendChild(body);
      li.appendChild(label);
      stepsList.appendChild(li);
    });

    const pct = active.length > 0 ? Math.round((doneCount / active.length) * 100) : 0;
    if (progressText) progressText.textContent = `${doneCount} / ${active.length}`;
    if (progressFill) progressFill.style.width = `${pct}%`;
  }

  const resetBtn = el("resetChecklistBtn");
  if (resetBtn) {
    resetBtn.addEventListener("click", () => {
      setupState.done = {};
      saveState(setupState);
      renderSetupSteps();
    });
  }

  // =========================================================================
  // 3. YAML Job Board Generator & Live Check Estimator
  // =========================================================================
  const fields = [
    "slotName", "goal", "includeSpace", "presentsMode", "museumMode",
    "jobsMode", "includeMissions", "housesMode", "includeFishing", "includeSecrets", "includeShops",
    "presentGoalCount", "museumGoalCollections", "jobGoalCount", "startingCash", "trapPercentage",
    "gateVehicles", "energyLink", "deathLink", "deathLinkMode"
  ];

  function estimateCheckCount() {
    const space = el("includeSpace").checked || el("goal").value === "void_boss";
    let total = 0;

    const pm = el("presentsMode").value;
    if (pm === "milestones") total += space ? 10 : 6;
    else if (pm === "all") total += space ? 171 : 120;

    const mm = el("museumMode").value;
    if (mm === "collections_only") total += space ? 16 : 13;
    else if (mm === "artifacts_and_collections") total += space ? 83 : 68;

    const jm = el("jobsMode").value;
    if (jm === "unique_jobs") total += space ? 47 : 37;
    else if (jm === "all_dispensors") total += space ? 58 : 48;

    if (el("includeMissions").checked) total += space ? 77 : 44;

    const hm = el("housesMode").value;
    if (hm === "affordable") total += space ? 25 : 16;
    else if (hm === "all") total += space ? 33 : 23;

    if (el("includeFishing").checked) total += space ? 18 : 11;
    if (el("includeSecrets").checked) total += 4;
    if (el("includeShops").checked) total += 4;

    return { total, space };
  }

  function buildYaml() {
    const slot = (el("slotName").value || "WobblyPlayer").trim();
    const goal = el("goal").value;
    const includeSpace = el("includeSpace").checked || goal === "void_boss";
    if (goal === "void_boss" && !el("includeSpace").checked) {
      el("includeSpace").checked = true;
    }

    const lines = [
      `name: ${slot}`,
      "description: Generated with Wobbly Life Decrypted Player Hub",
      "game: Wobbly Life",
      "Wobbly Life:",
      `  goal: ${goal}`,
      `  include_space: ${includeSpace}`,
      `  presents_mode: ${el("presentsMode").value}`,
      `  museum_mode: ${el("museumMode").value}`,
      `  jobs_mode: ${el("jobsMode").value}`,
      `  include_missions: ${el("includeMissions").checked}`,
      `  houses_mode: ${el("housesMode").value}`,
      `  include_fishing: ${el("includeFishing").checked}`,
      `  include_secrets: ${el("includeSecrets").checked}`,
      `  include_shops: ${el("includeShops").checked}`,
      `  present_goal_count: ${Number(el("presentGoalCount").value) || 40}`,
      `  museum_goal_collections: ${Number(el("museumGoalCollections").value) || 6}`,
      `  job_goal_count: ${Number(el("jobGoalCount").value) || 15}`,
      `  starting_cash: ${Number(el("startingCash").value) || 0}`,
      `  trap_percentage: ${Number(el("trapPercentage").value) || 0}`,
      `  gate_vehicles: ${el("gateVehicles").checked}`,
      `  energy_link: ${el("energyLink").checked}`,
      `  death_link: ${el("deathLink").checked}`,
      `  death_link_mode: ${el("deathLinkMode").value}`,
    ];
    return lines.join("\n") + "\n";
  }

  function renderYaml() {
    const yaml = buildYaml();
    el("yamlPreview").textContent = yaml;

    const safeSlot = (el("slotName").value || "WobblyPlayer").trim().replace(/[^a-zA-Z0-9_-]/g, "_") || "WobblyPlayer";
    const fnameEl = el("yamlFilename");
    if (fnameEl) fnameEl.textContent = `${safeSlot}_WobblyLife.yaml`;

    const est = estimateCheckCount();
    const estEl = el("estimatedChecks");
    const scopeEl = el("estimatedScope");
    if (estEl) estEl.textContent = String(est.total);
    if (scopeEl) scopeEl.textContent = est.space ? "Wobbly Island + Space" : "Wobbly Island";

    const dlWrap = el("deathLinkModeWrap");
    if (dlWrap) dlWrap.style.opacity = el("deathLink").checked ? "1" : "0.55";
  }

  fields.forEach((id) => {
    const node = el(id);
    if (node) {
      node.addEventListener("input", renderYaml);
      node.addEventListener("change", renderYaml);
    }
  });

  const presets = {
    casual: {
      goal: "present_hunt", includeSpace: false, presentsMode: "milestones",
      museumMode: "collections_only", jobsMode: "unique_jobs", includeMissions: true,
      housesMode: "affordable", includeFishing: false, includeSecrets: true, includeShops: true,
      presentGoalCount: 40, museumGoalCollections: 6, jobGoalCount: 15, startingCash: 200, trapPercentage: 0,
      gateVehicles: false, energyLink: false, deathLink: false, deathLinkMode: "respawn"
    },
    space: {
      goal: "void_boss", includeSpace: true, presentsMode: "all",
      museumMode: "artifacts_and_collections", jobsMode: "unique_jobs", includeMissions: true,
      housesMode: "all", includeFishing: true, includeSecrets: true, includeShops: true,
      presentGoalCount: 80, museumGoalCollections: 10, jobGoalCount: 20, startingCash: 500, trapPercentage: 10,
      gateVehicles: true, energyLink: false, deathLink: false, deathLinkMode: "respawn"
    },
    museum: {
      goal: "museum_curator", includeSpace: false, presentsMode: "milestones",
      museumMode: "artifacts_and_collections", jobsMode: "unique_jobs", includeMissions: true,
      housesMode: "affordable", includeFishing: false, includeSecrets: true, includeShops: true,
      presentGoalCount: 40, museumGoalCollections: 8, jobGoalCount: 15, startingCash: 300, trapPercentage: 0,
      gateVehicles: false, energyLink: false, deathLink: false, deathLinkMode: "respawn"
    },
    allrounder: {
      goal: "all_rounder", includeSpace: true, presentsMode: "milestones",
      museumMode: "collections_only", jobsMode: "unique_jobs", includeMissions: true,
      housesMode: "affordable", includeFishing: true, includeSecrets: true, includeShops: true,
      presentGoalCount: 60, museumGoalCollections: 8, jobGoalCount: 18, startingCash: 350, trapPercentage: 5,
      gateVehicles: false, energyLink: true, deathLink: false, deathLinkMode: "respawn"
    }
  };

  document.querySelectorAll("[data-preset]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const p = presets[btn.dataset.preset];
      if (!p) return;
      Object.entries(p).forEach(([k, v]) => {
        const node = el(k);
        if (!node) return;
        if (node.type === "checkbox") node.checked = v;
        else node.value = String(v);
      });
      renderYaml();
      el("copyStatus").textContent = `Loaded preset: ${btn.textContent.trim()}`;
    });
  });

  el("copyBtn").addEventListener("click", async () => {
    try {
      await navigator.clipboard.writeText(buildYaml());
      el("copyStatus").textContent = "Copied YAML to clipboard!";
    } catch (_) {
      el("copyStatus").textContent = "Select the preview above to copy manually.";
    }
  });

  el("downloadBtn").addEventListener("click", () => {
    const slot = (el("slotName").value || "WobblyPlayer").trim().replace(/[^a-zA-Z0-9_-]/g, "_") || "WobblyPlayer";
    const blob = new Blob([buildYaml()], { type: "text/yaml;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = `${slot}_WobblyLife.yaml`;
    a.click();
    URL.revokeObjectURL(url);
    el("copyStatus").textContent = `Downloaded ${slot}_WobblyLife.yaml!`;
  });

  // =========================================================================
  // 4. World Atlas Tabs (Wobbly Island vs Space Sector)
  // =========================================================================
  const worldTabs = Array.from(document.querySelectorAll(".world-tab"));
  const panelIsland = el("panel-island");
  const panelSpace = el("panel-space");

  worldTabs.forEach((tab) => {
    tab.addEventListener("click", () => {
      const isSpace = tab.dataset.world === "space";
      worldTabs.forEach((t) => {
        const active = t === tab;
        t.classList.toggle("is-active", active);
        t.setAttribute("aria-selected", String(active));
      });
      if (panelIsland) panelIsland.hidden = isSpace;
      if (panelSpace) panelSpace.hidden = !isSpace;
    });
  });

  renderSetupSteps();
  renderYaml();
})();
