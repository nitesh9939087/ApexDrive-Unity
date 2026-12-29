"""Plays Telegram for the test on the emulator (phone-login.sh): the person whose code stands in the file argv[2] opens the bot and presses YES."""
import json, os, sys, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
code = sys.argv[2]; news = []; seen = set(); face = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'face.jpg'), 'rb').read()

class Bot(BaseHTTPRequestHandler):
    def do_POST(self):
        what = self.path.rsplit('/', 1)[-1]; said = json.loads(self.rfile.read(int(self.headers.get('Content-Length') or 0) or 0) or b'{}') if self.headers.get('Content-Length') else json.loads(self.chunks() or b'{}'); back = True
        me = {'id': 42, 'is_bot': False, 'first_name': 'Nitesh'}; chat = {'id': 42, 'type': 'private'}
        if what == 'getMe': back = {'id': 1, 'is_bot': True, 'first_name': 'Apex', 'username': 'ApexTestBot'}
        elif what == 'getWebhookInfo': back = {'url': ''}
        elif what == 'getUserProfilePhotos': back = {'total_count': 1, 'photos': [[{'file_id': 'face', 'file_unique_id': 'f', 'width': 160, 'height': 160, 'file_size': len(face)}]]}
        elif what == 'getFile': back = {'file_id': 'face', 'file_unique_id': 'f', 'file_size': len(face), 'file_path': 'photos/face.jpg'}
        elif what == 'getUpdates':
            c = open(code).read().strip() if os.path.exists(code) else ''
            if c and c not in seen: seen.add(c); news.append({'message': {'message_id': 5, 'date': int(time.time()), 'chat': chat, 'from': me, 'text': '/start ' + c}})
            if not news: time.sleep(.5)
            back = [dict(update_id=int(time.time() * 1000), **news.pop(0))] if news else []
        else:
            print(what, json.dumps(said), flush=True)
            if 'reply_markup' in said: news.append({'callback_query': {'id': '7', 'from': me, 'data': said['reply_markup']['inline_keyboard'][0][0]['callback_data'], 'message': {'message_id': 6, 'date': 1, 'chat': chat}}})
        b = json.dumps({'ok': True, 'result': back}).encode(); self.send_response(200); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(b))); self.end_headers(); self.wfile.write(b)
    def do_GET(self):
        ok = self.path.endswith('/photos/face.jpg'); print('GET', 'the photo' if ok else '?', flush=True); self.send_response(200 if ok else 404); self.send_header('Content-Length', str(len(face) if ok else 0)); self.end_headers(); self.wfile.write(face if ok else b'')
    def chunks(self):
        b = b''
        while True:
            n = int(self.rfile.readline().strip() or b'0', 16); d = self.rfile.read(n); self.rfile.readline(); b += d
            if n == 0: return b
    def log_message(self, *a): pass

ThreadingHTTPServer(('127.0.0.1', int(sys.argv[1])), Bot).serve_forever()
