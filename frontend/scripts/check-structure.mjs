import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import ts from 'typescript';

const sourceRoot = new URL('../src/', import.meta.url);
const violations = [];
let checked = 0;

function check(path, name) {
  const file = ts.createSourceFile(name, readFileSync(path, 'utf8'), ts.ScriptTarget.Latest, true);
  const declarations = file.statements.filter(node =>
    ts.isClassDeclaration(node) || ts.isInterfaceDeclaration(node) ||
    ts.isTypeAliasDeclaration(node) || ts.isEnumDeclaration(node),
  );

  if (declarations.length > 1) {
    violations.push(`${name}: expected at most one principal type.`);
  }
  for (const declaration of declarations) {
    const typeName = declaration.name?.getText(file);
    const filename = typeName?.replace(/([a-z\d])([A-Z])/g, '$1-$2').toLowerCase();
    if (`${filename}.ts` !== name) {
      violations.push(`${name}: filename does not match ${typeName}.`);
    }
  }

  function visit(node) {
    if (ts.isClassDeclaration(node) || ts.isClassExpression(node)) {
      const line = position => file.getLineAndCharacterOfPosition(position).line + 1;
      const first = line(node.getStart(file));
      const last = line(node.getEnd() - 1);
      if (node.parent !== file) {
        violations.push(`${name}:${first}: nested classes are not allowed.`);
      }
      if (last - first + 1 > 250) {
        violations.push(`${name}:${first}-${last}: class exceeds 250 physical lines.`);
      }
    }
    ts.forEachChild(node, visit);
  }

  visit(file);
  checked++;
}

for (const entry of readdirSync(sourceRoot, { recursive: true, withFileTypes: true })) {
  if (entry.isFile() && entry.name.endsWith('.ts')) {
    check(join(entry.parentPath, entry.name), entry.name);
  }
}

if (violations.length) {
  console.error(violations.join('\n'));
  process.exitCode = 1;
} else {
  console.log(`Checked ${checked} TypeScript files: principal type names, nesting and class size.`);
}
