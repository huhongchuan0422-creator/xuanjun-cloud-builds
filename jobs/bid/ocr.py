"""Optional offline OCR. No user paths, temporary documents or remote calls."""
import math
import os
import subprocess
import sys
from time import monotonic

_ENGINE = "/usr/bin/tesseract"
_MAX_PAGES = 12
_DOCUMENT_SECONDS = 60
_PAGE_SECONDS = 12


def _render(index, models=None):
    """Isolated renderer: input PDF bytes, output a bounded grayscale PGM."""
    import resource
    resource.setrlimit(resource.RLIMIT_AS, (768 << 20, 768 << 20))
    import pypdfium2
    doc = pypdfium2.PdfDocument(sys.stdin.buffer.read((32 << 20) + 1))
    try:
        page = doc[index]
        try:
            w, h = page.get_size()
            if not all(math.isfinite(n) and 1 <= n <= 20000 for n in (w, h)):
                raise ValueError("page geometry")
            scale = min(3.0, 3000 / max(w, h), math.sqrt(6_000_000 / (w * h)))
            bitmap = page.render(scale=scale, grayscale=True)
            try:
                width, height = bitmap.width, bitmap.height
                if bitmap.n_channels != 1 or width * height > 6_010_000:
                    raise ValueError("raster format")
                pixels = bytes(bitmap.buffer)
                output = sys.stdout.buffer
                if models:
                    from tesserocr import PyTessBaseAPI, PSM
                    with PyTessBaseAPI(path=models, lang="chi_sim+eng", psm=PSM.SINGLE_BLOCK) as api:
                        api.SetImageBytes(pixels, width, height, 1, bitmap.stride)
                        api.SetSourceResolution(round(72 * scale))
                        output.write(api.GetUTF8Text().encode("utf-8"))
                    return
                output.write(f"P5\n{width} {height}\n255\n".encode("ascii"))
                for row in range(height):
                    start = row * bitmap.stride
                    output.write(pixels[start:start + width])
            finally:
                bitmap.close()
        finally:
            page.close()
    finally:
        doc.close()


class OfflineOCR:
    def __init__(self):
        self.enabled = os.environ.get("BID_OCR") == "1"
        self.end = None
        self.attempts = 0
        self.notes = {}

    def _note(self, reason, page):
        self.notes.setdefault(reason, []).append(page)
        return ""

    def warnings(self):
        for reason, pages in self.notes.items():
            numbers = "、".join(map(str, pages[:12]))
            yield f"第 {numbers} 页（共 {len(pages)} 页）{reason}"

    def extract(self, data, page):
        models = os.environ.get("BID_TESSDATA")
        if not self.enabled or (not models and not os.access(_ENGINE, os.X_OK)):
            return self._note("暂不支持扫描件识别，请核对原件。", page)
        if self.end is None:
            self.end = monotonic() + _DOCUMENT_SECONDS
        if self.attempts >= _MAX_PAGES or monotonic() >= self.end:
            return self._note("未完成识别，请分册上传。", page)
        self.attempts += 1
        end = min(self.end, monotonic() + _PAGE_SECONDS)

        def run(command, content):
            remaining = end - monotonic()
            if remaining <= 0:
                raise subprocess.TimeoutExpired(command, 0)
            return subprocess.run(
                command, input=content, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                check=True, timeout=remaining, cwd="/",
                env={"LANG": "C.UTF-8", "OMP_THREAD_LIMIT": "1", "PATH": "/usr/bin:/bin"},
            ).stdout

        try:
            command = [sys.executable, "-I", os.path.abspath(__file__), str(page-1)]
            if models:
                result = run(command + [os.path.abspath(models)], data)
            else:
                raster = run(command, data)
                result = run([_ENGINE, "stdin", "stdout", "-l", "chi_sim+eng",
                              "--dpi", "200", "--psm", "6"], raster)
            text = result.decode("utf-8").strip()
        except subprocess.TimeoutExpired:
            return self._note("识别超时，请核对原件。", page)
        except (OSError, subprocess.CalledProcessError, UnicodeError):
            return self._note("扫描件识别失败，请核对原件。", page)
        if not text or len(text) > 100_000:
            return self._note("未识别出有效文字，请核对原件。", page)
        self._note("扫描件文字待核实，请核对原件中的日期、金额和资格要求。", page)
        return text


if __name__ == "__main__":
    _render(int(sys.argv[1]), sys.argv[2] if len(sys.argv) > 2 else None)
