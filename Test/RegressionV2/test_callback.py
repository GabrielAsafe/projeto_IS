"""Local checks for the test receiver. No middleware required."""
import http.client
import json
import unittest
from types import SimpleNamespace
import regression

class ReceiverTests(unittest.TestCase):
    def setUp(self):
        regression.ARGS = SimpleNamespace(callback_bind='127.0.0.1',callback_host='127.0.0.1')
        self.receiver = regression.Callback()
        self.addCleanup(self.receiver.close)
        self.client = http.client.HTTPConnection('127.0.0.1',self.receiver.server.server_port,timeout=4)
        self.addCleanup(self.client.close)

    def send(self, body, chunked=False):
        self.client.request('POST','/notify',body,{'Content-Type':'application/json'},encode_chunked=chunked)
        return self.client.getresponse().status

    def test_fixed(self):
        self.assertEqual(self.send(b'{"event":"creation"}'),204)
        self.assertEqual(self.receiver.receive(1),('/notify',{'event':'creation'}))

    def test_chunked(self):
        obj = {'event':'deletion','resource':{'content':'água'}}
        raw = json.dumps(obj,ensure_ascii=False).encode()
        self.assertEqual(self.send(iter(bytes([b]) for b in raw),True),204)
        self.assertEqual(self.receiver.receive(1),('/notify',obj))

    def test_invalid(self):
        self.assertEqual(self.send(b'{'),400)
        with self.assertRaisesRegex(AssertionError,'rejected POST'):
            self.receiver.check_errors()

if __name__ == '__main__':
    unittest.main()
