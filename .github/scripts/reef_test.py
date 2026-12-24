"""What the tests on a real Jellyfin have in common: calls to the server, waiting, results, the first setup."""
import http.server, json, sys, threading, time, urllib.error, urllib.request

NAME, PASSWORD = "reef", "reef-e2e"


class Server:
    """A Jellyfin server seen by one user (or by nobody, before signing in)."""

    failures = []

    def __init__(self, base, device="reef-e2e"):
        self.base, self.device, self.token, self.user = base.rstrip("/"), device, None, None

    def raw(self, method, path, body=None, headers=None):
        """Status and bytes of the answer, whatever the status."""
        data = None if body is None else json.dumps(body).encode()
        req = urllib.request.Request(self.base + path, data=data, method=method)
        req.add_header("Content-Type", "application/json")
        auth = f'MediaBrowser Client="Reef e2e", Device="ci", DeviceId="{self.device}", Version="1.0"'
        req.add_header("Authorization", auth + (f', Token="{self.token}"' if self.token else ""))
        for k, v in (headers or {}).items():
            req.add_header(k, v)
        try:
            with urllib.request.urlopen(req, timeout=120) as r:
                return r.status, r.read()
        except urllib.error.HTTPError as e:
            return e.code, e.read()

    def call(self, method, path, body=None, ok=(200, 202, 204), headers=None):
        status, raw = self.raw(method, path, body, headers)
        if status not in ok:
            raise SystemExit(f"{method} {path}: {status} {raw[:500]!r}")
        return json.loads(raw) if raw else None

    @staticmethod
    def wait(what, check, seconds=180):
        end = time.time() + seconds
        while time.time() < end:
            try:
                got = check()
                if got:
                    return got
            except (SystemExit, urllib.error.URLError, ConnectionError, OSError, ValueError):
                pass
            time.sleep(3)
        raise SystemExit("timed out waiting for " + what)

    @classmethod
    def expect(cls, name, cond, detail=""):
        print(("PASS " if cond else "FAIL ") + name + (f"  ({detail})" if detail else ""), flush=True)
        if not cond:
            cls.failures.append(name)

    @classmethod
    def finish(cls):
        print()
        if cls.failures:
            print("E2E FAILED:", ", ".join(cls.failures))
            sys.exit(1)
        print("E2E OK")

    def sign_in(self, name=NAME, password=PASSWORD):
        auth = self.call("POST", "/Users/AuthenticateByName", {"Username": name, "Pw": password})
        self.token, self.user = auth["AccessToken"], auth["User"]["Id"]
        return self

    def first_run(self):
        """The setup wizard of a fresh server, then signs in as its administrator."""
        self.wait("Jellyfin", lambda: self.call("GET", "/System/Info/Public"))
        # The server answers "starting" (503) for a while after its first page is up: wait for the wizard itself.
        self.wait("the setup wizard", lambda: self.call("POST", "/Startup/Configuration", {"UICulture": "en-US", "MetadataCountryCode": "US", "PreferredMetadataLanguage": "en"}) or True, 240)
        self.call("GET", "/Startup/User")
        self.call("POST", "/Startup/User", {"Name": NAME, "Password": PASSWORD})
        self.call("POST", "/Startup/Complete")
        return self.sign_in()

    def plugins(self):
        return self.call("GET", "/Plugins")

    def items(self, kind, fields="Path"):
        return self.call("GET", f"/Items?Recursive=true&IncludeItemTypes={kind}&Fields={fields}").get("Items") or []


class Inbox(http.server.BaseHTTPRequestHandler):
    """Where the plugins' notifications go in this test, instead of ntfy or Discord."""

    got = []

    def do_POST(self):
        body = b""
        if "chunked" in (self.headers.get("Transfer-Encoding") or ""):
            while size := int(self.rfile.readline().split(b";")[0], 16):
                body += self.rfile.read(size)
                self.rfile.readline()
            self.rfile.readline()
        else:
            body = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        Inbox.got.append(body.decode("utf-8"))
        self.send_response(200)
        self.end_headers()

    def log_message(self, *a):
        pass

    @staticmethod
    def open():
        """From now on it takes messages, at INBOX for a plugin in the container."""
        threading.Thread(target=http.server.ThreadingHTTPServer(("0.0.0.0", 2580), Inbox).serve_forever, daemon=True).start()

    @staticmethod
    def take(seconds=20):
        """What came since the last look, waiting a little for it."""
        end = time.time() + seconds
        while not Inbox.got and time.time() < end:
            time.sleep(1)
        out, Inbox.got = Inbox.got, []
        return [json.loads(x) for x in out]


INBOX = "http://host.docker.internal:2580"
