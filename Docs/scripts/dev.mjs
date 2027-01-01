import fs from "node:fs";
import path from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const binary = path.join(root, "node_modules", ".bin", process.platform === "win32" ? "docusaurus.cmd" : "docusaurus");
const watched = ["docusaurus.config.js", "sidebars.js", "src"].map((item) => path.join(root, item));
const reloadable = /\.(js|mjs|cjs|json)$/;

let server = null;
let restarting = false;
let timer = null;
let stopping = false;

function start() {
  server = spawn(binary, ["start", ...process.argv.slice(2)], { cwd: root, stdio: "inherit", shell: process.platform === "win32" });
  server.on("exit", (code) => {
    server = null;
    if (restarting) {
      restarting = false;
      start();
    } else if (!stopping) {
      process.exit(code ?? 0);
    }
  });
}

function restart(file) {
  clearTimeout(timer);
  timer = setTimeout(() => {
    console.log(`\n[dev] ${path.relative(root, file)} changed, restarting...\n`);
    if (server) {
      restarting = true;
      server.kill("SIGINT");
    } else {
      start();
    }
  }, 300);
}

for (const item of watched) {
  const folder = fs.statSync(item).isDirectory();
  fs.watch(item, { recursive: folder }, (event, name) => {
    const file = folder && name ? path.join(item, name) : item;
    if (!folder || reloadable.test(file)) {
      restart(file);
    }
  });
}

function stop() {
  stopping = true;
  if (server) {
    server.on("exit", () => process.exit(0));
    server.kill("SIGINT");
  } else {
    process.exit(0);
  }
}

process.on("SIGINT", stop);
process.on("SIGTERM", stop);

start();
