# 网页调试台的本地服务: 静态文件 + POST /shot?name=xxx 把画布截图存到 shots/(供 AI 读图迭代)
import http.server, os, sys, urllib.parse
ROOT = os.path.dirname(os.path.abspath(__file__))
class H(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k): super().__init__(*a, directory=ROOT, **k)
    def end_headers(self):
        self.send_header('Cache-Control', 'no-store'); super().end_headers()
    def do_POST(self):
        u = urllib.parse.urlparse(self.path)
        if u.path != '/shot': self.send_error(404); return
        name = urllib.parse.parse_qs(u.query).get('name', ['shot'])[0]
        name = ''.join(c for c in name if c.isalnum() or c in '_-') or 'shot'
        data = self.rfile.read(int(self.headers.get('Content-Length', 0)))
        with open(os.path.join(ROOT, 'shots', name + '.jpg'), 'wb') as f: f.write(data)
        self.send_response(200); self.end_headers(); self.wfile.write(b'ok')
    def log_message(self, *a): pass
http.server.ThreadingHTTPServer(('127.0.0.1', int(sys.argv[1]) if len(sys.argv) > 1 else 8765), H).serve_forever()
