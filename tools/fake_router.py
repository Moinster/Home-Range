"""A pretend UPnP router for tools/matchtest.sh. It only writes down what it is asked. Usage: fake_router.py <port> <log>"""
import http.server, re, sys
log = open(sys.argv[2], 'a', buffering=1)
KIND = 'urn:schemas-upnp-org:service:WANIPConnection:1'
class H(http.server.BaseHTTPRequestHandler):
    def out(self, code, text):
        b = text.encode(); self.send_response(code); self.send_header('Content-Type', 'text/xml'); self.send_header('Content-Length', str(len(b))); self.end_headers(); self.wfile.write(b)
    def do_GET(self): self.out(200, f'<?xml version="1.0"?><root xmlns="urn:schemas-upnp-org:device-1-0"><device><serviceList><service><serviceType>{KIND}</serviceType><controlURL>/ctl</controlURL></service></serviceList></device></root>')
    def do_POST(self):
        body = self.rfile.read(int(self.headers.get('Content-Length', 0))).decode(); what = self.headers.get('SOAPAction', '').strip('"').split('#')[-1]
        log.write(what + ' ' + ' '.join(re.findall(r'<New(\w+)>([^<]*)<', body) and [f'{k}={v}' for k, v in re.findall(r'<New(\w+)>([^<]*)<', body)]) + '\n')
        extra = '<NewExternalIPAddress>203.0.113.7</NewExternalIPAddress>' if what == 'GetExternalIPAddress' else ''
        self.out(200, f'<?xml version="1.0"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/"><s:Body><u:{what}Response xmlns:u="{KIND}">{extra}</u:{what}Response></s:Body></s:Envelope>')
    def log_message(self, *a): pass
http.server.HTTPServer(('127.0.0.1', int(sys.argv[1])), H).serve_forever()
