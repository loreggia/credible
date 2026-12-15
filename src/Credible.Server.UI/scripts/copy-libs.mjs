// Copies the libraries the UI serves from wwwroot/lib: the text-security fonts (masked inputs) and the variable fonts
// of the brand (index.css and the normal-style woff2 files of each @fontsource-variable package).
import { copyFileSync, mkdirSync, readdirSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const projectDir = join(dirname(fileURLToPath(import.meta.url)), "..");
const nodeModules = join(projectDir, "..", "..", "node_modules");
const libDir = join(projectDir, "wwwroot", "lib");

// copies the files (not the folders) in sourceDir that match the filter into targetDir
function copyFiles(sourceDir, targetDir, filter = () => true) {
  const files = readdirSync(sourceDir, { withFileTypes: true }).filter((entry) => entry.isFile() && filter(entry.name));
  if (files.length === 0) {
    throw new Error(`No files to copy in ${sourceDir}`);
  }
  mkdirSync(targetDir, { recursive: true });
  for (const file of files) {
    copyFileSync(join(sourceDir, file.name), join(targetDir, file.name));
  }
}

copyFiles(join(nodeModules, "text-security"), join(libDir, "text-security"));

const fontsDir = join(nodeModules, "@fontsource-variable");
for (const font of readdirSync(fontsDir, { withFileTypes: true }).filter((entry) => entry.isDirectory())) {
  const sourceDir = join(fontsDir, font.name);
  const targetDir = join(libDir, "fonts", font.name);
  copyFiles(sourceDir, targetDir, (name) => name === "index.css");
  copyFiles(join(sourceDir, "files"), join(targetDir, "files"), (name) => name.endsWith("-wght-normal.woff2"));
}
