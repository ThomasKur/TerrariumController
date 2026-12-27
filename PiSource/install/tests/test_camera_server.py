import http.client
from pathlib import Path
import subprocess
import sys
import unittest


CAMERA_SERVER = Path(__file__).resolve().parents[1] / "camera-server.py"


class CameraServerTests(unittest.TestCase):
    def setUp(self):
        self.process = subprocess.Popen(
            [sys.executable, "-u", str(CAMERA_SERVER), "0"],
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
        self.connections = []
        line = self.process.stdout.readline().decode("utf-8").strip()
        self.assertTrue(line.startswith("Camera streaming server listening on port "), line)
        self.port = int(line.rsplit(" ", 1)[1])

    def tearDown(self):
        for connection in self.connections:
            connection.close()
        if self.process.stdin and not self.process.stdin.closed:
            self.process.stdin.close()
        try:
            self.process.wait(timeout=5)
        except subprocess.TimeoutExpired:
            self.process.kill()
            self.process.wait(timeout=5)
        self.process.stdout.close()
        self.process.stderr.close()

    def connect(self, method="GET"):
        connection = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        self.connections.append(connection)
        connection.request(method, "/")
        return connection.getresponse()

    def send_frame(self, frame, first=False):
        header = (
            b"Content-type: image/jpeg\r\nContent-length: "
            + str(len(frame)).encode("ascii")
            + b"\r\n\r\n"
        )
        self.process.stdin.write(
            (b"--ffmpeg\r\n" if first else b"")
            + header
            + frame
            + b"\r\n--ffmpeg\r\n"
        )
        self.process.stdin.flush()

    def read_frame(self, response):
        self.assertEqual(b"--frame\r\n", response.readline())
        self.assertEqual(b"Content-Type: image/jpeg\r\n", response.readline())
        length = int(response.readline().split(b":", 1)[1])
        self.assertEqual(b"\r\n", response.readline())
        frame = response.read(length)
        self.assertEqual(b"\r\n", response.read(2))
        return frame

    def test_multiple_viewers_receive_frames_and_can_reconnect(self):
        first_frame = b"\xff\xd8first\r\n--ffmpeg\r\nframe\xff\xd9"
        second_frame = b"\xff\xd8second frame\xff\xd9"
        self.send_frame(first_frame, first=True)

        first = self.connect()
        second = self.connect()
        for response in (first, second):
            self.assertEqual(200, response.status)
            self.assertEqual("multipart/x-mixed-replace; boundary=frame", response.getheader("Content-Type"))
            self.assertEqual(first_frame, self.read_frame(response))

        self.connections[0].close()
        self.send_frame(second_frame)
        self.assertEqual(second_frame, self.read_frame(second))
        third = self.connect()
        self.assertEqual(second_frame, self.read_frame(third))

    def test_head_reports_mjpeg_content_type_without_streaming(self):
        response = self.connect("HEAD")
        self.assertEqual(200, response.status)
        self.assertEqual("multipart/x-mixed-replace; boundary=frame", response.getheader("Content-Type"))
        self.assertEqual(b"", response.read())

    def test_input_failure_stops_server_for_service_restart(self):
        self.process.stdin.write(b"not-a-boundary\r\n")
        self.process.stdin.flush()
        self.assertNotEqual(0, self.process.wait(timeout=5))
        self.assertIn(b"Invalid camera stream boundary", self.process.stderr.read())


if __name__ == "__main__":
    unittest.main()
