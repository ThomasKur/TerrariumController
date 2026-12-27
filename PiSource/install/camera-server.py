#!/usr/bin/env python3
import http.server
import sys
import threading


class Frames:
    def __init__(self):
        self.condition = threading.Condition()
        self.frame = None
        self.version = 0
        self.stopped = False

    def publish(self, frame):
        with self.condition:
            self.frame = frame
            self.version += 1
            self.condition.notify_all()

    def stop(self):
        with self.condition:
            self.stopped = True
            self.condition.notify_all()


class CameraServer(http.server.ThreadingHTTPServer):
    def __init__(self, address):
        super().__init__(address, CameraHandler)
        self.frames = Frames()


class CameraHandler(http.server.BaseHTTPRequestHandler):
    server: CameraServer

    def send_stream_headers(self):
        self.send_response(200)
        self.send_header("Content-Type", "multipart/x-mixed-replace; boundary=frame")
        self.send_header("Cache-Control", "no-store, no-cache, must-revalidate")
        self.end_headers()

    def do_HEAD(self):
        self.send_stream_headers()

    def do_GET(self):
        self.send_stream_headers()
        self.connection.settimeout(10)
        frames = self.server.frames
        version = 0
        try:
            while True:
                with frames.condition:
                    frames.condition.wait_for(lambda: frames.stopped or frames.version != version)
                    if frames.stopped:
                        return
                    frame = frames.frame
                    version = frames.version

                if frame is None:
                    raise RuntimeError("Camera frame notification without a frame")
                self.wfile.write(
                    b"--frame\r\nContent-Type: image/jpeg\r\nContent-Length: "
                    + str(len(frame)).encode("ascii")
                    + b"\r\n\r\n"
                    + frame
                    + b"\r\n"
                )
                self.wfile.flush()
        except (BrokenPipeError, ConnectionResetError, ConnectionAbortedError, TimeoutError):
            return


def read_line(stream):
    line = stream.readline(4097)
    if not line:
        raise EOFError("Camera stream ended")
    if len(line) > 4096:
        raise ValueError("Camera stream header is too long")
    return line


def read_frames(stream, frames):
    boundary = b"--ffmpeg\r\n"
    if read_line(stream) != boundary:
        raise ValueError("Invalid camera stream boundary")

    while True:
        length = None
        while True:
            line = read_line(stream)
            if line == b"\r\n":
                break
            if line.lower().startswith(b"content-length:"):
                if length is not None:
                    raise ValueError("Duplicate camera frame length")
                length = int(line.split(b":", 1)[1].strip())

        if length is None or length <= 0 or length > 64 * 1024 * 1024:
            raise ValueError("Invalid camera frame length")
        frame = stream.read(length)
        if len(frame) != length:
            raise EOFError("Camera stream ended during a frame")
        frames.publish(frame)

        if read_line(stream) != b"\r\n" or read_line(stream) != boundary:
            raise ValueError("Invalid camera frame boundary")


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8080
    with CameraServer(("", port)) as server:
        def consume_frames():
            try:
                read_frames(sys.stdin.buffer, server.frames)
            except (EOFError, OSError, ValueError) as error:
                print(f"Camera stream failed: {error}", file=sys.stderr, flush=True)
            finally:
                server.frames.stop()
                server.shutdown()

        threading.Thread(target=consume_frames, daemon=True).start()
        print(f"Camera streaming server listening on port {server.server_port}", flush=True)
        server.serve_forever()
    return 1


if __name__ == "__main__":
    sys.exit(main())
