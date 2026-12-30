#!/usr/bin/env python3
"""SOLID regression suite (spec §§2–4); standard library except optional MQTT/XSD."""
import argparse
import datetime as dt
import http.server
import json
import pathlib
import queue
import sqlite3
import sys
import threading
import time
import unittest
import urllib.error
import urllib.parse
import urllib.request
import uuid

ROOT = '/api/solid'
TYPES = ('application', 'channel', 'data-record', 'subscription')
FIELDS = {
    'application': {'res-type', 'resource-name', 'resource-desc', 'dt-creation'},
    'channel': {'res-type', 'resource-name', 'resource-desc', 'dt-creation'},
    'data-record': {'res-type', 'resource-name', 'content-type', 'content', 'dt-creation', 'dt-expiration'},
    'subscription': {'res-type', 'resource-name', 'evt', 'endpoint', 'dt-creation', 'dt-expiration'},
}
ARGS = None


def uid():
    return 'reg-' + uuid.uuid4().hex[:16]


def app_body(name=None, desc='regression'):
    return resource('application', name, **{'resource-desc': desc})


def channel_body(name=None, desc='regression'):
    return resource('channel', name, **{'resource-desc': desc})


def dr_body(name=None, content='45', media='text/plain', expiry=''):
    return resource('data-record', name, **{'content-type': media, 'content': content, 'dt-expiration': expiry})


def sub_body(name=None, evt=1, endpoint='http://127.0.0.1:1/notify', expiry=''):
    return resource('subscription', name, evt=evt, endpoint=endpoint, **{'dt-expiration': expiry})


def resource(kind, name=None, **kw):
    d = {'res-type': kind, **kw}
    if name is not None:
        d['resource-name'] = name
    return d


def now_iso(seconds=0, zone=None):
    return (dt.datetime.now(zone) + dt.timedelta(seconds=seconds)).isoformat(timespec='seconds')


def request(base, method, path, body=None, headers=None):
    headers = {'Accept': 'application/json', **(headers or {})}
    if body is not None:
        headers['Content-Type'] = 'application/json'
        body = json.dumps(body).encode()
    req = urllib.request.Request(base.rstrip('/') + path, data=body, headers=headers, method=method)
    try:
        response = urllib.request.urlopen(req, timeout=ARGS.timeout)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        raw = response.read().decode('utf-8', errors='replace')
        try:
            data = json.loads(raw) if raw else None
        except ValueError:
            data = raw
        return response.status, data, response.headers


def parse_date(s):
    if not isinstance(s, str) or 'T' not in s:
        raise ValueError(f'not an ISO datetime: {s!r}')
    return dt.datetime.fromisoformat(s.replace('Z', '+00:00'))


def wait_until(predicate, timeout, interval=.25):
    end = time.monotonic() + timeout
    while True:
        value = predicate()
        if value:
            return value
        if time.monotonic() >= end:
            return None
        time.sleep(interval)


def path_for(parent, obj):
    return parent + ('/subs/' if obj['res-type'] == 'subscription' else '/') + urllib.parse.quote(obj['resource-name'], safe='')


class Offline(unittest.TestCase):
    """Read-only inspection of delivered database and isolated SQL recreation."""
    def setUp(self):
        if not ARGS.offline:
            self.skipTest('profile --offline not selected')
        self.repo = ARGS.repo
        db = self.repo / 'Data/database.db'
        self.assertTrue(db.is_file(), f'Missing {db}')
        self.db = sqlite3.connect(db.resolve().as_uri() + '?mode=ro', uri=True)
        self.addCleanup(self.db.close)

    def recreated(self):
        conn = sqlite3.connect(':memory:')
        self.addCleanup(conn.close)
        for name in ('schema.sql', 'seed.sql'):
            conn.executescript((self.repo / 'Data' / name).read_text(encoding='utf-8-sig'))
        return conn

    def required_seed(self, conn):
        for query, label in [
            ("SELECT 1 FROM Applications WHERE ResourceName='app1'", 'app1'),
            ("SELECT 1 FROM Channels c JOIN Applications a ON a.Id=c.AppID WHERE a.ResourceName='app1' AND c.ResourceName='channel1'", 'app1/channel1'),
            ("SELECT 1 FROM DataRecords d JOIN Channels c ON c.Id=d.ChannelID JOIN Applications a ON a.Id=c.AppID WHERE a.ResourceName='app1' AND c.ResourceName='channel1' AND d.ResourceName='dr1'", 'app1/channel1/dr1'),
            ("SELECT 1 FROM Subscriptions s JOIN Channels c ON c.Id=s.ChannelID JOIN Applications a ON a.Id=c.AppID WHERE a.ResourceName='app1' AND c.ResourceName='channel1' AND s.ResourceName='sub1'", 'app1/channel1/subs/sub1'),
        ]:
            with self.subTest(resource=label):
                self.assertIsNotNone(conn.execute(query).fetchone(), f'missing {label}')

    def test_DB01_integrity(self):
        self.assertEqual(self.db.execute('PRAGMA integrity_check').fetchall(), [('ok',)])
        self.assertEqual(self.db.execute('PRAGMA foreign_key_check').fetchall(), [])

    def test_DB02_submitted_required_sample(self):
        self.required_seed(self.db)

    def test_DB03_scripts_recreate_required_sample(self):
        self.required_seed(self.recreated())

    def test_DB04_scripts_recreate_same_sample(self):
        # Compare business values/paths, not generated IDs or dynamic timestamps.
        rebuilt = self.recreated()
        queries = {
            'Applications': 'SELECT ResourceName, ResourceDesc FROM Applications',
            'Channels': 'SELECT a.ResourceName,c.ResourceName,c.ResourceDesc FROM Channels c JOIN Applications a ON a.Id=c.AppID',
            'DataRecords': 'SELECT a.ResourceName,c.ResourceName,d.ResourceName,d.ContentType,d.Content,d.DtExpiration FROM DataRecords d JOIN Channels c ON c.Id=d.ChannelID JOIN Applications a ON a.Id=c.AppID',
            'Subscriptions': 'SELECT a.ResourceName,c.ResourceName,s.ResourceName,s.EVT,s.Endpoint,s.DtExpiration FROM Subscriptions s JOIN Channels c ON c.Id=s.ChannelID JOIN Applications a ON a.Id=c.AppID',
        }
        for table, query in queries.items():
            with self.subTest(table=table):
                actual, expected = (set(conn.execute(query)) for conn in (self.db, rebuilt))
                self.assertTrue(actual == expected, f'{table}: delivered={len(actual)}, SQL={len(expected)}, only delivered={len(actual-expected)}, only SQL={len(expected-actual)}')

    def test_DB05_schema_constraints_cascade(self):
        conn = self.recreated()
        conn.execute('PRAGMA foreign_keys=ON')
        with self.assertRaises(sqlite3.IntegrityError):
            conn.execute("INSERT INTO Applications(ResType,ResourceName,ResourceDesc,DtCreation) VALUES('application','app1','','2000-01-01T00:00:00')")
        conn.execute("DELETE FROM Applications WHERE ResourceName='app1'")
        for table in ('Channels', 'DataRecords', 'Subscriptions'):
            self.assertEqual(conn.execute(f'SELECT COUNT(*) FROM {table}').fetchone()[0], 0)

    def test_DB06_creation_timestamps_and_evt(self):
        for table in ('Applications', 'Channels', 'DataRecords', 'Subscriptions'):
            for (value,) in self.db.execute(f'SELECT DtCreation FROM {table}'):
                parse_date(value)
        self.assertEqual(self.db.execute('SELECT COUNT(*) FROM Subscriptions WHERE EVT NOT IN (1,2)').fetchone()[0], 0)

    def test_DB07_humidity_sample_range(self):
        rows = self.db.execute("SELECT d.Content FROM DataRecords d JOIN Channels c ON c.Id=d.ChannelID JOIN Applications a ON a.Id=c.AppID WHERE a.ResourceName='moisture-app' AND c.ResourceName='moisture-channel'").fetchall()
        if not rows:
            self.skipTest('No persisted simulation data; run SENSOR01 to verify simulation')
        self.assertTrue(all(0 <= int(row[0]) <= 100 for row in rows))

    def test_XSD01_schema_and_reference_document(self):
        try:
            from lxml import etree
        except ImportError:
            self.skipTest('Install lxml for XSD checks')
        schema = etree.XMLSchema(etree.parse(str(self.repo / 'Simulation/Schemas/notifications.xsd')))
        doc = etree.XML(b'<notifications><notification><event>creation</event><path>/api/solid/a/c/d</path><resource><res-type>data-record</res-type><resource-name>d</resource-name><content-type>text/plain</content-type><content>30</content><dt-creation>2026-01-01T00:00:00</dt-creation><dt-expiration/></resource><receivedAt>2026-01-01T00:00:00</receivedAt></notification></notifications>')
        schema.assertValid(doc)
        doc.find('.//receivedAt').text = 'not-a-date'
        self.assertFalse(schema.validate(doc), 'XSD must reject invalid timestamp')


class Callback:
    """Ephemeral HTTP POST receiver. No dependencies or writes to user applications."""
    def __init__(self):
        self.messages = queue.Queue()
        inbox = self.messages
        self.errors = queue.Queue()
        errors = self.errors
        class Handler(http.server.BaseHTTPRequestHandler):
            protocol_version = 'HTTP/1.1'
            def read_body(self):
                limit = 2 * 1024 * 1024
                self.connection.settimeout(8)
                encoding = self.headers.get('Transfer-Encoding', '').lower().strip()
                def exact(n):
                    data = self.rfile.read(n)
                    if len(data) != n:
                        raise ValueError('incomplete HTTP body')
                    return data
                if not encoding:
                    size = int(self.headers.get('Content-Length', '-1'))
                    if not 0 <= size <= limit:
                        raise ValueError('missing or invalid Content-Length')
                    return exact(size)
                if encoding != 'chunked' or 'Content-Length' in self.headers:
                    raise ValueError('unsupported or ambiguous Transfer-Encoding')
                body = bytearray()
                for _ in range(8192):
                    line = self.rfile.readline(4096)
                    if not line.endswith(b'\r\n'):
                        raise ValueError('missing chunk header')
                    size = int(line.split(b';', 1)[0].strip(), 16)
                    if not 0 <= size <= limit - len(body):
                        raise ValueError('invalid chunk size')
                    if not size:
                        for _ in range(100):
                            trailer = self.rfile.readline(8192)
                            if trailer == b'\r\n':
                                return bytes(body)
                            if not trailer.endswith(b'\r\n'):
                                break
                        raise ValueError('invalid HTTP trailers')
                    body.extend(exact(size))
                    if exact(2) != b'\r\n':
                        raise ValueError('invalid chunk terminator')
                raise ValueError('too many chunks')

            def do_POST(self):
                try:
                    msg = json.loads(self.read_body())
                    if not isinstance(msg, dict):
                        raise ValueError('expected notification object')
                    inbox.put((self.path, msg))
                    self.send_response(204)
                except (ValueError, OSError) as exc:
                    errors.put(f'{self.path}: {exc}')
                    self.send_response(400)
                self.send_header('Content-Length','0')
                self.send_header('Connection','close')
                self.end_headers()
            def log_message(self, *args):
                pass
        self.server = http.server.ThreadingHTTPServer((ARGS.callback_bind, 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()
        self.base = f'http://{ARGS.callback_host}:{self.server.server_port}'
    def receive(self, timeout):
        try:
            item = self.messages.get(timeout=timeout)
        except queue.Empty:
            self.check_errors()
            raise AssertionError(f'No POST received at {self.base} within {timeout}s. Check middleware logs and callback host.') from None
        self.check_errors()
        return item

    def check_errors(self):
        try:
            error = self.errors.get_nowait()
        except queue.Empty:
            return
        raise AssertionError(f'Callback rejected POST: {error}')

    def close(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join(timeout=3)


class Api(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not ARGS.api:
            raise unittest.SkipTest('profile --api not selected')
        try:
            status, data, _ = request(ARGS.base, 'GET', ROOT, headers={'solid-discovery': 'application'})
        except OSError as e:
            raise RuntimeError(f'Middleware unavailable at {ARGS.base}: {e}') from e
        if status != 200 or not isinstance(data, list):
            raise RuntimeError(f'Middleware preflight failed: {status} {data}')

    def call(self, method, path, expected, body=None, headers=None, base=None):
        status, data, h = request(base or ARGS.base, method, path, body, headers)
        self.assertIn(status, (expected,) if isinstance(expected, int) else expected, f'{method} {path}: HTTP {status}, body={data!r}')
        if status in (200, 201) and base is None:
            self.assertIn('application/json', h.get('Content-Type', ''), f'not JSON: {path}')
        return data, h

    def cleanup_app(self, path):
        self.call('DELETE', path, (204,404))

    def shape(self, obj, kind):
        self.assertIsInstance(obj, dict)
        self.assertEqual(set(obj), FIELDS[kind], 'incorrect public JSON properties or internal IDs exposed')
        self.assertEqual(obj['res-type'], kind)
        self.assertIsInstance(obj['resource-name'], str)
        self.assertTrue(obj['resource-name'].strip())
        parse_date(obj['dt-creation'])
        self.assertNotEqual(obj['dt-creation'], '2000-01-01T00:00:00')
        if 'dt-expiration' in obj and obj['dt-expiration']:
            parse_date(obj['dt-expiration'])
        if kind == 'subscription':
            self.assertIn(obj['evt'], (1,2))

    def create(self, parent, body):
        obj, h = self.call('POST', parent, 201, body)
        # Register root cleanup immediately even when response assertions fail.
        if parent == ROOT and isinstance(obj, dict) and obj.get('resource-name'):
            self.addCleanup(self.cleanup_app, path_for(parent, obj))
        self.shape(obj, body['res-type'])
        path = path_for(parent, obj)
        if h.get('Location'):
            self.assertEqual(urllib.parse.urlsplit(h['Location']).path, path)
        for key in FIELDS[body['res-type']] - {'resource-name', 'dt-creation'}:
            if key in body:
                self.assertEqual(obj[key], body[key])
        return path, obj

    def app(self):
        return self.create(ROOT, app_body(uid()))[0]

    def channel(self, parent=None, name=None):
        return self.create(parent or self.app(), channel_body(name or uid()))[0]

    def discover(self, path, kind):
        data, _ = self.call('GET', path, 200, headers={'solid-discovery': kind})
        self.assertIsInstance(data, list)
        self.assertTrue(all(isinstance(x, str) and x.startswith(ROOT + '/') for x in data))
        self.assertEqual(len(data), len(set(data)), 'duplicate discovery paths')
        return set(data)

    def test_A01_application_crud(self):
        name = uid()
        path, obj = self.create(ROOT, {**app_body(name), 'dt-creation': '2000-01-01T00:00:00'})
        self.assertEqual(obj['resource-name'], name)
        self.assertEqual(self.call('GET', path, 200)[0], obj)
        updated = self.call('PUT', path, 200, app_body(name, 'updated'))[0]
        self.shape(updated, 'application')
        self.assertEqual(updated, {**obj, 'resource-desc':'updated'})
        self.assertEqual(self.call('GET', path, 200)[0], updated)
        self.assertIn(path, self.discover(ROOT, 'application'))
        self.call('DELETE', path, 204)
        self.call('GET', path, 404)
        self.call('DELETE', path, 404)
        self.assertNotIn(path, self.discover(ROOT, 'application'))

    def test_A02_application_missing_duplicate_empty_name(self):
        name = uid()
        items = [self.create(ROOT, app_body(n))[1]['resource-name'] for n in (name,name,None,'')]
        self.assertEqual(items[0], name)
        self.assertEqual(len(set(items)), 4)

    def test_C01_channel_crud(self):
        parent = self.app()
        name = uid()
        path, obj = self.create(parent, {**channel_body(name), 'dt-creation': '2000-01-01T00:00:00'})
        self.assertEqual(obj['resource-name'], name)
        self.assertEqual(self.call('GET', path, 200)[0], obj)
        updated = self.call('PUT', path, 200, channel_body(name,'updated'))[0]
        self.shape(updated,'channel')
        self.assertEqual(updated, {**obj,'resource-desc':'updated'})
        self.assertEqual(self.call('GET', path, 200)[0], updated)
        self.assertEqual(self.discover(parent,'channel'), {path})
        self.call('DELETE',path,204)
        self.call('GET',path,404)
        self.assertEqual(self.discover(parent,'channel'),set())

    def test_C02_channel_names_and_scope(self):
        first, second = self.app(), self.app()
        name = uid()
        names = [self.create(first,channel_body(n))[1]['resource-name'] for n in (name,name,None,'')]
        self.assertEqual(len(set(names)),4)
        self.assertEqual(names[0], name)
        self.assertEqual(self.create(second,channel_body(name))[1]['resource-name'],name)

    def test_D01_data_record_crd_media_and_immutable(self):
        ch = self.channel()
        for media, content in [('application/json','{"humidity":42}'),('application/xml','<humidity>42</humidity>'),('text/plain','42')]:
            with self.subTest(media=media):
                path,obj = self.create(ch,{**dr_body(uid(),content,media), 'dt-creation':'2000-01-01T00:00:00'})
                self.assertEqual(self.call('GET',path,200)[0],obj)
                self.call('PUT',path,(405,404),dr_body(obj['resource-name'],'changed'))
                self.assertEqual(self.call('GET',path,200)[0],obj)
                self.assertIn(path,self.discover(ch,'data-record'))
                self.call('DELETE',path,204)
                self.call('GET',path,404)
                self.assertNotIn(path,self.discover(ch,'data-record'))

    def test_D02_record_auto_name_and_scope(self):
        app=self.app(); a=self.channel(app); b=self.channel(app); name=uid()
        results=[self.create(a,dr_body(n))[1]['resource-name'] for n in (name,name,None,'')]
        self.assertEqual(len(set(results)),4)
        self.assertEqual(results[0],name)
        self.assertEqual(self.create(b,dr_body(name))[1]['resource-name'],name)

    def test_S01_subscription_crd_virtual_path_immutable(self):
        ch=self.channel()
        for evt in (1,2):
            path,obj=self.create(ch,sub_body(uid(),evt))
            self.assertIn('/subs/',path)
            self.assertEqual(self.call('GET',path,200)[0],obj)
            self.call('PUT',path,(405,404),sub_body(obj['resource-name'],3-evt))
            self.assertEqual(self.call('GET',path,200)[0],obj)
            self.call('GET',ch+'/'+obj['resource-name'],404)
            self.assertIn(path,self.discover(ch,'subscription'))
            self.call('DELETE',path,204)
            self.call('GET',path,404)
            self.assertNotIn(path,self.discover(ch,'subscription'))

    def test_S02_subscription_auto_name_and_scope(self):
        app=self.app(); a=self.channel(app); b=self.channel(app); name=uid()
        results=[self.create(a,sub_body(n))[1]['resource-name'] for n in (name,name,None,'')]
        self.assertEqual(len(set(results)),4)
        self.assertEqual(results[0],name)
        self.assertEqual(self.create(b,sub_body(name))[1]['resource-name'],name)

    def test_S03_only_evt_1_or_2(self):
        ch=self.channel()
        for evt in (0,-1,3,99,None,'1'):
            with self.subTest(evt=evt):
                self.call('POST',ch,400,sub_body(uid(),evt))
        self.assertEqual(self.discover(ch,'subscription'),set())

    def test_DISC01_all_types_all_scopes(self):
        a=self.app(); b=self.app(); c1=self.channel(a); c2=self.channel(a); c3=self.channel(b)
        # Delete-event subscriptions avoid HTTP during setup.
        r1=self.create(c1,dr_body(uid()))[0]; r2=self.create(c2,dr_body(uid()))[0]; r3=self.create(c3,dr_body(uid()))[0]
        s1=self.create(c1,sub_body(uid(),2))[0]; s2=self.create(c2,sub_body(uid(),2))[0]; s3=self.create(c3,sub_body(uid(),2))[0]
        root_expected=({a,b},{c1,c2,c3},{r1,r2,r3},{s1,s2,s3})
        for kind, expected in zip(TYPES,root_expected):
            self.assertTrue(expected <= self.discover(ROOT,kind))
        for path, sets in [(a,(set(),{c1,c2},{r1,r2},{s1,s2})), (b,(set(),{c3},{r3},{s3})),(c1,(set(),set(),{r1},{s1})),(r1,(set(),)*4),(s1,(set(),)*4)]:
            for kind,expected in zip(TYPES,sets):
                with self.subTest(scope=path,kind=kind):
                    self.assertEqual(self.discover(path,kind),expected)
        for p in (a,c1,r1,s1):
            self.assertIsInstance(self.call('GET',p,200)[0],dict)
        self.call('GET',ROOT,(400,404,405))

    def test_ERR01_missing_wrong_restype_rename_or_parent(self):
        a=self.app(); c=self.channel(a); missing=ROOT+'/'+uid()
        for p,body in [(ROOT,{'resource-name':uid()}),(a,{'resource-name':uid()}),(c,{'resource-name':uid()}),(ROOT,channel_body(uid())),(a,app_body(uid())),(c,channel_body(uid()))]:
            with self.subTest(path=p,body=body):
                self.call('POST',p,400,body)
        self.call('PUT',a,400,{'resource-desc':'x'})
        self.call('PUT',c,400,{'resource-desc':'x'})
        self.call('PUT',a,400,app_body(uid()))
        self.call('PUT',c,400,channel_body(uid()))
        for p in (missing,missing+'/ch',c+'/missing',c+'/subs/missing'):
            self.call('GET',p,404); self.call('DELETE',p,404)
        self.call('POST',missing,404,channel_body(uid()))
        self.call('POST',a+'/missing',404,dr_body(uid()))
        self.call('POST',a+'/missing',404,sub_body(uid()))

    def test_ERR02_nonstring_restype_is_client_error(self):
        c=self.channel()
        for value in (1,{},[],True):
            with self.subTest(value=value):
                self.call('POST',c,400,{**dr_body(uid()),'res-type':value})

    def test_ERR03_invalid_endpoint_rejected(self):
        c=self.channel()
        for endpoint in ('', 'not-an-url', 'ftp://localhost/file'):
            with self.subTest(endpoint=endpoint):
                self.call('POST',c,400,sub_body(uid(),1,endpoint))

    def test_ERR04_invalid_expiration_rejected(self):
        c=self.channel()
        for body in (dr_body(uid(),expiry='not-an-iso-date'),sub_body(uid(),expiry='not-an-iso-date')):
            with self.subTest(kind=body['res-type']):
                self.call('POST',c,400,body)

    def test_CASCADE01_app_and_channel_cleanup(self):
        a=self.app(); c=self.channel(a); d=self.create(c,dr_body(uid()))[0]; s=self.create(c,sub_body(uid(),2))[0]
        self.call('DELETE',c,204)
        for p in (c,d,s): self.call('GET',p,404)
        c=self.channel(a); d=self.create(c,dr_body(uid()))[0]; s=self.create(c,sub_body(uid(),2))[0]
        self.call('DELETE',a,204)
        for p in (a,c,d,s): self.call('GET',p,404)
        for kind,p in zip(TYPES,(a,c,d,s)): self.assertNotIn(p,self.discover(ROOT,kind))

    def test_EXP01_future_expiry_and_no_expiration(self):
        c=self.channel(); expiry=now_iso(4)
        d=self.create(c,dr_body(uid(),expiry=expiry))[0]; s=self.create(c,sub_body(uid(),2,expiry=expiry))[0]
        keepd=self.create(c,dr_body(uid()))[0]; keeps=self.create(c,sub_body(uid(),2))[0]
        self.call('GET',d,200); self.call('GET',s,200)
        def removed():
            return all(request(ARGS.base,'GET',p)[0]==404 for p in (d,s))
        self.assertTrue(wait_until(removed,ARGS.expiry_timeout), 'expiration not processed')
        self.call('GET',keepd,200); self.call('GET',keeps,200)
        self.assertEqual(self.discover(c,'data-record'),{keepd})
        self.assertEqual(self.discover(c,'subscription'),{keeps})

    def test_EXP02_iso_timezone_offset(self):
        c=self.channel(); expiry=now_iso(3,dt.timezone(dt.timedelta(hours=14)))
        d=self.create(c,dr_body(uid(),expiry=expiry))[0]; s=self.create(c,sub_body(uid(),2,expiry=expiry))[0]
        self.assertTrue(wait_until(lambda: all(request(ARGS.base,'GET',p)[0]==404 for p in (d,s)),ARGS.expiry_timeout), 'valid ISO8601 offset not compared as instant')

    def assert_notification(self, received, event, dr, path):
        self.assertEqual(received.get('event'),event)
        self.assertEqual(received.get('resource'),dr)
        self.assertEqual(received.get('path'),path)

    def test_N01_http_creation_deletion_and_channel_scope(self):
        cb=Callback(); self.addCleanup(cb.close)
        a=self.app(); c=self.channel(a); other=self.channel(a)
        self.create(c,sub_body(uid(),1,cb.base+'/create'))
        self.create(c,sub_body(uid(),2,cb.base+'/delete'))
        self.create(other,sub_body(uid(),1,cb.base+'/other'))
        p,d=self.create(c,dr_body(uid()))
        route,msg=cb.receive(timeout=ARGS.timeout)
        self.assertEqual(route,'/create'); self.assert_notification(msg,'creation',d,p)
        self.call('DELETE',p,204)
        route,msg=cb.receive(timeout=ARGS.timeout)
        self.assertEqual(route,'/delete'); self.assert_notification(msg,'deletion',d,p)
        with self.assertRaises(queue.Empty): cb.messages.get(timeout=1)
        cb.check_errors()

    def test_N02_http_expiration_and_expired_subscription(self):
        cb=Callback(); self.addCleanup(cb.close)
        c=self.channel(); self.create(c,sub_body(uid(),2,cb.base+'/delete'))
        self.create(c,sub_body(uid(),1,cb.base+'/expired',now_iso(-30)))
        p,d=self.create(c,dr_body(uid(),expiry=now_iso(3)))
        route,msg=cb.receive(timeout=ARGS.expiry_timeout)
        self.assertEqual(route,'/delete'); self.assert_notification(msg,'deletion',d,p)
        self.call('GET',p,404)
        with self.assertRaises(queue.Empty): cb.messages.get(timeout=1)
        cb.check_errors()

    def test_N03_mqtt_creation_deletion_topic_and_payload(self):
        if not ARGS.mqtt: self.skipTest('profile --mqtt not selected')
        try: import paho.mqtt.client as mqtt
        except ImportError: self.fail('Install paho-mqtt>=2 with --mqtt')
        c=self.channel(); endpoint=urllib.parse.urlsplit(ARGS.mqtt)
        topic=c.lstrip('/'); inbox=queue.Queue(); subscribed=threading.Event()
        client=mqtt.Client(mqtt.CallbackAPIVersion.VERSION2,client_id=uid())
        client.on_connect=lambda cl,ud,flags,reason,props: cl.subscribe(topic,qos=1) if not reason.is_failure else None
        client.on_subscribe=lambda cl,ud,mid,reasons,props: subscribed.set() if not any(r.is_failure for r in reasons) else None
        client.on_message=lambda cl,ud,msg: inbox.put((msg.topic,json.loads(msg.payload)))
        client.connect(endpoint.hostname,endpoint.port or 1883,keepalive=30)
        client.loop_start()
        def close(): client.disconnect(); client.loop_stop()
        self.addCleanup(close)
        self.assertTrue(subscribed.wait(ARGS.timeout),'MQTT subscription not acknowledged')
        self.create(c,sub_body(uid(),1,ARGS.mqtt)); self.create(c,sub_body(uid(),2,ARGS.mqtt))
        p,d=self.create(c,dr_body(uid())); t,msg=inbox.get(timeout=ARGS.timeout)
        self.assertEqual(t,topic); self.assert_notification(msg,'creation',d,p)
        self.call('DELETE',p,204); t,msg=inbox.get(timeout=ARGS.timeout)
        self.assertEqual(t,topic); self.assert_notification(msg,'deletion',d,p)

    def test_DOC01_openapi_covers_routes_and_discovery_header(self):
        spec,_=self.call('GET','/swagger/v1/swagger.json',200)
        grouped={}
        import re
        for path,ops in spec['paths'].items():
            grouped.setdefault(re.sub(r'\{[^}]+\}','{}',path),{}).update(ops)
        required={ROOT:{'get','post'},ROOT+'/{}':{'get','post','put','delete'},ROOT+'/{}/{}':{'get','post','put','delete'},ROOT+'/{}/{}/{}':{'get','delete'},ROOT+'/{}/{}/subs/{}':{'get','delete'}}
        for path,methods in required.items():
            with self.subTest(path=path):
                self.assertTrue(methods <= set(grouped.get(path,{})),f'OpenAPI missing methods at {path}')
                get=grouped.get(path,{}).get('get',{})
                params=get.get('parameters',[])
                self.assertTrue(any(p.get('in')=='header' and p.get('name','').lower()=='solid-discovery' for p in params),f'OpenAPI missing discovery header at {path}')

    def test_VAL01_valve_end_to_end_boundary(self):
        if not ARGS.valve: self.skipTest('profile --valve not selected')
        # Start valve without running moisture-sensor; deterministic values are posted to SOLID.
        c=self.channel(); self.create(c,sub_body(uid(),1,ARGS.valve.rstrip('/')+'/notify'))
        status=self.call('GET','/status',200,base=ARGS.valve)[0]
        threshold=status['threshold']; self.assertTrue(1<=threshold<=99,'use threshold between 1 and 99')
        for humidity,expected in [(0,True),(threshold-1,True),(threshold,False),(100,False),(threshold-1,True)]:
            with self.subTest(humidity=humidity):
                self.create(c,dr_body(uid(),str(humidity)))
                self.assertEqual(self.call('GET','/status',200,base=ARGS.valve)[0]['valveOpen'],expected)

    def test_VAL02_xml_persistence_and_schema(self):
        if not ARGS.valve: self.skipTest('profile --valve not selected')
        if not ARGS.xml: self.fail('Supply --xml path to notifications.xml')
        try: from lxml import etree
        except ImportError: self.fail('Install lxml for --valve')
        c=self.channel(); self.create(c,sub_body(uid(),1,ARGS.valve.rstrip('/')+'/notify')); self.create(c,sub_body(uid(),2,ARGS.valve.rstrip('/')+'/notify'))
        p,d=self.create(c,dr_body(uid(),'25')); self.call('DELETE',p,204)
        self.assertTrue(ARGS.xml.exists(),f'missing {ARGS.xml}')
        doc=etree.parse(str(ARGS.xml)); schema=etree.XMLSchema(etree.parse(str(ARGS.repo/'Simulation/Schemas/notifications.xsd')))
        schema.assertValid(doc)
        matching=doc.xpath('//notification[path=$p]',p=p)
        self.assertEqual([x.findtext('event') for x in matching],['creation','deletion'])
        for element in matching:
            self.assertEqual({e.tag:e.text or '' for e in element.find('resource')},d)

    def test_VAL03_threshold_configuration(self):
        if not ARGS.valve or ARGS.expected_threshold is None:
            self.skipTest('profile --valve with --expected-threshold not selected')
        status=self.call('GET','/status',200,base=ARGS.valve)[0]
        self.assertEqual(status['threshold'],ARGS.expected_threshold,'configured threshold must be reflected in API')

    def test_VAL04_invalid_request(self):
        if not ARGS.valve: self.skipTest('profile --valve not selected')
        self.call('POST','/notify',400,{'event':'creation','path':'/missing'},base=ARGS.valve)

    def test_SENSOR01_live_measurements(self):
        if not ARGS.sensor: self.skipTest('profile --sensor not selected')
        c=ROOT+'/moisture-app/moisture-channel'
        before=self.discover(c,'data-record'); start=time.monotonic()
        def new_records():
            paths=self.discover(c,'data-record')-before
            return paths if len(paths)>=4 else None
        paths=wait_until(new_records,10,interval=.5)
        self.assertTrue(paths,'expected >=4 new readings in 10 seconds')
        rows=[self.call('GET',p,200)[0] for p in paths]
        times=sorted(parse_date(row['dt-creation']) for row in rows)
        self.assertTrue(all(0<=int(row['content'])<=100 for row in rows))
        self.assertTrue(all(0.5 <= (b-a).total_seconds() <= 2.0 for a,b in zip(times,times[1:])),f'intervals out of tolerance: {times}; elapsed {time.monotonic()-start:.1f}s')


class Result(unittest.TextTestResult):
    def __init__(self,*args,**kwargs):
        super().__init__(*args,**kwargs); self.records=[]; self.bad={}
    def startTest(self,test): self.started=time.monotonic(); super().startTest(test)
    def addSubTest(self,test,subtest,err):
        super().addSubTest(test,subtest,err)
        if err: self.bad.setdefault(test.id(),[]).append({'subtest':str(subtest),'detail':self._exc_info_to_string(err,test)})
    def record(self,test,status,detail=None):
        self.records.append({'test':test.id(),'status':status,'detail':detail})
    def addSuccess(self,test): super().addSuccess(test); self.record(test,'PASS')
    def addFailure(self,test,err): super().addFailure(test,err); self.record(test,'FAIL',self._exc_info_to_string(err,test))
    def addError(self,test,err): super().addError(test,err); self.record(test,'ERROR',self._exc_info_to_string(err,test))
    def addSkip(self,test,reason): super().addSkip(test,reason); self.record(test,'SKIP',reason)
    def stopTest(self,test):
        if test.id() in self.bad: self.record(test,'FAIL',self.bad.pop(test.id()))
        super().stopTest(test)


def main():
    global ARGS
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--repo', type=pathlib.Path,default=pathlib.Path(__file__).resolve().parents[2])
    p.add_argument('--offline',action='store_true',help='validate DB, SQL, and XSD without services')
    p.add_argument('--api',action='store_true',help='live middleware tests (use disposable DB)')
    p.add_argument('--base',default='http://localhost:8765')
    p.add_argument('--mqtt',metavar='MQTT_URL',help='optional MQTT broker (requires paho-mqtt)')
    p.add_argument('--valve',metavar='HTTP_URL',help='optional dedicated running WaterValve, no sensor')
    p.add_argument('--xml',type=pathlib.Path,help='WaterValve notifications.xml path')
    p.add_argument('--expected-threshold',type=int,help='assert user-configured valve threshold')
    p.add_argument('--sensor',action='store_true',help='optional running MoistureSensor')
    p.add_argument('--callback-bind',default='127.0.0.1')
    p.add_argument('--callback-host',default='127.0.0.1',help='host reachable by middleware')
    p.add_argument('--timeout',type=float,default=10)
    p.add_argument('--expiry-timeout',type=float,default=18)
    p.add_argument('--json',type=pathlib.Path,help='write machine-readable outcomes')
    p.add_argument('--pattern',help='run only test IDs containing substring')
    ARGS=p.parse_args()
    if ARGS.mqtt or ARGS.valve or ARGS.sensor: ARGS.api=True
    if not ARGS.api and not ARGS.offline: ARGS.offline=True
    if ARGS.valve and ARGS.sensor: p.error('Run deterministic --valve and live --sensor in separate invocations')
    loader=unittest.TestLoader()
    if ARGS.pattern: loader.testNamePatterns=['*'+ARGS.pattern+'*']
    suite=unittest.TestSuite()
    if ARGS.offline: suite.addTests(loader.loadTestsFromTestCase(Offline))
    if ARGS.api: suite.addTests(loader.loadTestsFromTestCase(Api))
    if suite.countTestCases() == 0: p.error('No tests match the selected profile/pattern')
    result=unittest.TextTestRunner(verbosity=2,resultclass=Result).run(suite)
    if ARGS.json:
        cases = {}
        for entry in result.records:
            old = cases.get(entry['test'])
            if old is None or entry['status'] in ('FAIL','ERROR'): cases[entry['test']] = entry
        counts = {status:sum(entry['status']==status for entry in cases.values()) for status in ('PASS','FAIL','ERROR','SKIP')}
        ARGS.json.parent.mkdir(parents=True,exist_ok=True)
        ARGS.json.write_text(json.dumps({'tests_run':result.testsRun,'case_counts':counts,'failure_events':len(result.failures),'error_events':len(result.errors),'skip_events':len(result.skipped),'records':result.records},indent=2,ensure_ascii=False),encoding='utf-8')
    failed_ids = {t.id().split(' (')[0] for t,_ in result.failures}
    print(f'Failed cases: {len(failed_ids)} | Failure events: {len(result.failures)} | Errors: {len(result.errors)} | Skips: {len(result.skipped)}')
    return 0 if result.wasSuccessful() else 1

if __name__=='__main__': sys.exit(main())
