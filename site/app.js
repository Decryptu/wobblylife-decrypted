(function () {
  const CHECKLIST_KEY = "wobblylife_decrypted_checklist_v1";

  // Persist setup checklist state
  const boxes = Array.from(document.querySelectorAll('#checklist input[type="checkbox"]'));
  try {
    const saved = JSON.parse(localStorage.getItem(CHECKLIST_KEY) || "{}");
    boxes.forEach((box) => {
      box.checked = Boolean(saved[box.dataset.step]);
      box.addEventListener("change", () => {
        const next = {};
        boxes.forEach((b) => { next[b.dataset.step] = b.checked; });
        localStorage.setItem(CHECKLIST_KEY, JSON.stringify(next));
      });
    });
  } catch (_) {}

  const el = (id) => document.getElementById(id);
  const fields = [
    "slotName", "goal", "includeSpace", "presentsMode", "museumMode",
    "jobsMode", "includeMissions", "housesMode", "includeFishing", "includeSecrets", "includeShops",
    "presentGoalCount", "museumGoalCollections", "jobGoalCount", "startingCash", "trapPercentage",
    "gateVehicles", "energyLink", "deathLink", "deathLinkMode"
  ];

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

  function render() {
    el("yamlPreview").textContent = buildYaml();
  }

  fields.forEach((id) => {
    const node = el(id);
    if (node) {
      node.addEventListener("input", render);
      node.addEventListener("change", render);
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
      render();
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
    const slot = (el("slotName").value || "WobblyPlayer").trim().replace(/[^a-zA-Z0-9_-]/g, "_");
    const blob = new Blob([buildYaml()], { type: "text/yaml;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = `${slot}_WobblyLife.yaml`;
    a.click();
    URL.revokeObjectURL(url);
  });

  render();
})();
