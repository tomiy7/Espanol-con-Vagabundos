// Backend servisi dozvoljavaju samo Origin http://localhost:3000. QA kopija sajta radi na :3100,
// pa ovaj proxy (510x -> 520x) samo menja Origin zaglavlje; telo i status odgovora se ne diraju.
import http from 'node:http';

for (const [from, to] of [[5101, 5201], [5102, 5202], [5103, 5203], [5104, 5204]]) {
  const handler = (req, res) => {
    const origin = req.headers.origin;
    const headers = { ...req.headers, host: `localhost:${to}` };
    if (origin) headers.origin = 'http://localhost:3000';
    const up = http.request({ host: '127.0.0.1', port: to, path: req.url, method: req.method, headers }, (r) => {
      const out = { ...r.headers };
      if (out['access-control-allow-origin'] && origin) out['access-control-allow-origin'] = origin;
      res.writeHead(r.statusCode, out);
      r.pipe(res);
    });
    up.on('error', () => { if (!res.headersSent) res.writeHead(502); res.end(); });
    req.pipe(up);
  };
  for (const host of ['127.0.0.1', '::1']) http.createServer(handler).listen(from, host);
}
console.log('proxy ready');

// Lazni Courses servis za server-renderovane strane (page.route ih ne vidi, poziva ih Next server).
// Ponasanje bira ID kursa: /courses/fault-500, fault-hang, fault-html, fault-empty; lista /courses uvek 500.
http.createServer((req, res) => {
  if (req.url.includes('fault-hang')) return;
  if (req.url.includes('fault-html')) { res.writeHead(200, { 'content-type': 'text/html' }); return res.end('<h1>proxy</h1>'); }
  if (req.url.includes('fault-empty')) { res.writeHead(200, { 'content-type': 'application/json' }); return res.end('{}'); }
  res.writeHead(500, { 'content-type': 'application/json' });
  res.end('{"message":"boom SECRET_STACK"}');
}).listen(5199, '127.0.0.1');
