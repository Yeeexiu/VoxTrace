"""First-run configuration and local server for VoxTrace on Windows x64."""
import ctypes
import os
from pathlib import Path
import runpy
import shutil
import sys
import threading

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
ENGINE = ROOT / "breeze-tts"
MODEL = ENGINE / "checkpoints" / "Breeze-TTS-2"
DEPS = ROOT / "runtime" / "packages"
REV = "3e28c5151381a722f1d8661b4118c298caa77aa4"


def progress(message):
    print(message, flush=True)
    (HERE / "progress.txt").write_text(message, encoding="utf-8")


def watch_window(pid):
    kernel = ctypes.WinDLL("kernel32")
    kernel.OpenProcess.restype = ctypes.c_void_p
    parent = kernel.OpenProcess(0x100000, False, pid)
    if not parent:
        raise SystemExit("Window closed")
    def watch():
        if kernel.WaitForSingleObject(ctypes.c_void_p(parent), 0xffffffff) == 0:
            os._exit(0)
    threading.Thread(target=watch, daemon=True).start()


def install():
    if DEPS.is_dir():
        return
    progress("正在安装 PyTorch CUDA 和语音依赖")
    from pip._internal.cli.main import main
    stage = DEPS.with_name("packages.installing")
    if stage.exists():
        shutil.rmtree(stage)
    result = main(["--isolated", "install", "--disable-pip-version-check",
                   "--no-cache-dir", "--no-compile", "--only-binary=:all:",
                   "--find-links", str(HERE), "--target", str(stage), "--timeout", "120", "--retries", "5",
                   "--extra-index-url", "https://download.pytorch.org/whl/cu128",
                   "-r", str(HERE / "windows.txt")])
    if result:
        raise RuntimeError("Dependency installation failed")
    stage.rename(DEPS)
    sys.path.insert(0, str(DEPS))


def seed_presets():
    # Never merge starter content into an existing library or re-add deleted roles.
    library = ROOT / "outputs" / "音色角色"
    marker = library / ".presets-initialized"
    if marker.exists():
        return
    library.mkdir(parents=True, exist_ok=True)
    if not any(library.iterdir()):
        for role in sorted((HERE / "presets").iterdir()):
            if role.is_dir() and len(role.name) == 32:
                shutil.copytree(role, library / role.name)
    marker.touch()


def prepare():
    import torch
    if not torch.cuda.is_available():
        raise RuntimeError("CUDA unavailable. Check NVIDIA GPU, driver and Visual C++ x64 runtime.")
    if not all((MODEL / f).is_file() for f in (
        "config.json", "tokenizer.json", "model.safetensors.index.json",
        "model-00001-of-00002.safetensors", "model-00002-of-00002.safetensors",
        "audio_tokenizer/model.safetensors", "audio_tokenizer/config.json",
        "tokenizer_config.json", "generation_config.json", "special_tokens_map.json",
        "audio_tokenizer/configuration.json", "audio_tokenizer/preprocessor_config.json",
        "LICENSE")):
        progress("正在从 Hugging Face 下载模型（约 7.65 GB）")
        from huggingface_hub import snapshot_download
        snapshot_download("BreezeBlue/Breeze-TTS-2", revision=REV, local_dir=str(MODEL),
                          allow_patterns=["*.json", "*.safetensors", "LICENSE", "NOTICE", "README.md"],
                          max_workers=3)
    progress("正在加载语音模型")


if __name__ == "__main__":
    os.chdir(ENGINE)
    sys.stdout = sys.stderr = open(HERE / "backend.log", "a", encoding="utf8", buffering=1)
    import faulthandler
    faulthandler.enable(file=sys.stderr)
    watch_window(int(sys.argv[1]))
    if not (HERE / "accepted-v1.1").exists():
        raise SystemExit("Read the model license and launch VoxTrace.exe first.")
    install()
    sys.path.insert(0, str(ENGINE))
    prepare()
    seed_presets()
    sys.argv = ["breeze_infer.api", str(MODEL), "--host", "127.0.0.1", "--port", "17860", "--no-fast-all"]
    runpy.run_module("breeze_infer.api", run_name="__main__")

