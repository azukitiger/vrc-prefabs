const kinds = {
  float: "float",
  bool: "bool",
  boolean: "bool",
  int: "int",
  integer: "int",
  trigger: "trigger",
};

function text(node) {
  if (node.type === "text" || node.type === "inlineCode") {
    return node.value;
  }
  return (node.children || []).map(text).join("");
}

function visit(node) {
  if (node.type === "table") {
    const [header, ...rows] = node.children;
    const titles = header.children.map((cell) => text(cell).trim());
    const columns = titles.map((title) => /type|expression/i.test(title));
    const expression = titles.findIndex((title) => /^expression type$/i.test(title));
    const synced = titles.findIndex((title) => /^synced$/i.test(title));
    for (const row of rows) {
      row.children.forEach((cell, index) => {
        if (index === synced) {
          const mark = text(cell).replace(/\uFE0F/g, "").trim();
          const state = mark === "\u2714" ? "yes" : mark === "\u2716" ? "no" : null;
          if (state) {
            cell.children = [{ type: "html", value: `<span class="synced-mark synced-mark--${state}" role="img" aria-label="${state === "yes" ? "Synced" : "Not synced"}"></span>` }];
          }
          return;
        }
        const match = /^([A-Za-z]+)(?:\s+(\d+))?$/.exec(text(cell).trim());
        const value = match ? match[1] : "";
        const kind = kinds[value.toLowerCase()];
        if (columns[index] && kind) {
          const size = match[2] ? Number(match[2]) : kind === "bool" ? 1 : 8;
          const bits = index === expression ? `<span class="type-pill__bits">${size} ${size === 1 ? "bit" : "bits"}</span>` : "";
          cell.children = [{ type: "html", value: `<span class="type-pill type-pill--${kind}">${value}${bits}</span>` }];
        }
      });
    }
    return;
  }
  (node.children || []).forEach(visit);
}

module.exports = function typePills() {
  return visit;
};
