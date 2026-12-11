import { createReadStream } from 'node:fs';
import { stat } from 'node:fs/promises';
import { createServer, request } from 'node:http';
import { extname, resolve, sep } from 'node:path';

const [directory, port, apiPort] = process.argv.slice(2);
if (!directory || ![port, apiPort].every(value => /^\d+$/.test(value ?? '') && Number(value) > 0 && Number(value) <= 65535)) {
  throw new Error('Uso: node serve.mjs directorio-browser puerto-web puerto-api');
}

const root = resolve(directory);
const host = '127.0.0.1';
const origin = `http://${host}:${port}`;
const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8', '.json': 'application/json', '.svg': 'image/svg+xml' };

function proxy(req, res) {
  const upstream = request({ hostname: host, port: Number(apiPort), path: req.url, method: req.method,
    headers: { ...req.headers, host: `${host}:${apiPort}` } }, response => {
    res.writeHead(response.statusCode, response.headers);
    response.pipe(res);
  });
  upstream.on('error', () => {
    if (!res.headersSent) res.writeHead(502);
    res.end();
  });
  req.pipe(upstream);
}

async function serve(req, res) {
  if (req.headers.host !== `${host}:${port}`) {
    res.writeHead(421).end();
    return;
  }
  const pathname = decodeURIComponent(new URL(req.url, origin).pathname);
  if (pathname.startsWith('/api/')) {
    proxy(req, res);
    return;
  }
  if (req.method !== 'GET' && req.method !== 'HEAD') {
    res.writeHead(405).end();
    return;
  }

  const file = resolve(root, extname(pathname) ? `.${pathname}` : 'index.html');
  if (!file.startsWith(root + sep)) {
    res.writeHead(403).end();
    return;
  }
  if (!(await stat(file)).isFile()) {
    res.writeHead(404).end();
    return;
  }
  res.writeHead(200, { 'content-type': types[extname(file)] ?? 'application/octet-stream' });
  if (req.method === 'HEAD') res.end();
  else createReadStream(file).on('error', () => res.destroy()).pipe(res);
}

createServer((req, res) => {
  serve(req, res).catch(() => {
    if (!res.headersSent) res.writeHead(404);
    res.end();
  });
}).listen(Number(port), host, () => process.stdout.write(`Demo QA: ${origin}\n`));
