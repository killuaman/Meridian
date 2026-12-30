"""Local deterministic GET server for real HTTP engine and Windows manual testing."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import re, time
DATA=bytes(range(251))*16711
class Handler(BaseHTTPRequestHandler):
 def do_GET(self):
  if self.path.startswith('/redirect'):
   self.send_response(302); self.send_header('Location','/file.zip'); self.end_headers(); return
  if self.path.startswith('/denied'):
   self.send_error(403); return
  data=DATA
  if self.path.startswith('/empty'): data=b''
  start,end=0,len(data)-1
  match=re.fullmatch(r'bytes=(\d+)-(\d*)',self.headers.get('Range',''))
  ranged=match and not self.path.startswith('/plain')
  if ranged:
   start=int(match[1]); end=min(int(match[2]) if match[2] else end,end)
   if start>=len(data):
    self.send_response(416); self.send_header('Content-Range',f'bytes */{len(data)}'); self.send_header('Content-Length','0'); self.end_headers(); return
  self.send_response(206 if ranged else 200)
  self.send_header('ETag','"fixture-v1"'); self.send_header('Accept-Ranges','bytes'); self.send_header('Content-Type','application/octet-stream')
  self.send_header('Content-Length',str(end-start+1))
  if ranged: self.send_header('Content-Range',f'bytes {start}-{end}/{len(data)}')
  self.end_headers()
  try:
   for offset in range(start,end+1,32768):
    self.wfile.write(data[offset:min(offset+32768,end+1)])
    if self.path.startswith('/slow'): time.sleep(.08)
  except (BrokenPipeError,ConnectionResetError,ConnectionAbortedError): pass
 def log_message(self,*args): pass
if __name__=='__main__':
 print('Fixture: http://127.0.0.1:8765/file.zip',flush=True)
 ThreadingHTTPServer(('127.0.0.1',8765),Handler).serve_forever()
