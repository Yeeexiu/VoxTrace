import filecmp, re, shutil, struct, tempfile, zipfile, zlib
from fastapi import Response
import io, json, os, uuid, wave, threading
from pathlib import Path
from fastapi import APIRouter, Form, UploadFile, Header, HTTPException
from fastapi.responses import FileResponse

root = Path(__file__).resolve().parents[2] / "outputs" / "音色角色"
root.mkdir(parents=True, exist_ok=True)
router = APIRouter(prefix="/voices")
lock = threading.RLock()

def check(token):
    if token != "local":
        raise HTTPException(403)

def path_for(key):
    if len(key)!=32 or any(c not in "0123456789abcdef" for c in key):
        raise HTTPException(404)
    path=root/key
    if not (path/"role.json").is_file():
        raise HTTPException(404)
    return path

@router.get("")
def all_roles():
    with lock:
        rows=[]
        for f in root.glob("*/role.json"):
            if len(f.parent.name)!=32: continue
            try:
                m=json.loads(f.read_text(encoding="utf8"))
                rows.append(dict(id=f.parent.name,name=m["name"],text=m["text"],instruction=m.get("instruction") or ""))
            except (OSError,ValueError,KeyError,TypeError):
                continue
        return sorted(rows,key=lambda r:r["name"])

def write_role(folder,name,text,**metadata):
    name=name.strip()
    if not name or len(name)>48 or not text.strip(): raise HTTPException(400,"请填写名称和原文")
    if any(r["id"]!=folder.name and r["name"].casefold()==name.casefold() for r in all_roles()):
        raise HTTPException(409,"角色名称已存在")
    folder.mkdir(exist_ok=True)
    tmp=folder/"role.tmp"
    tmp.write_text(json.dumps(dict(metadata,name=name,text=text),ensure_ascii=False,indent=2),encoding="utf8")
    tmp.replace(folder/"role.json")

@router.post("")
def create(audio:UploadFile,name:str=Form(),text:str=Form(),x_breeze:str=Header(),instruction:str=Form("")):
    check(x_breeze)
    data=audio.file.read()
    try:
        with wave.open(io.BytesIO(data)) as wav:
            if not wav.getnframes(): raise ValueError()
    except (ValueError,wave.Error,EOFError):
        raise HTTPException(400,"请使用有效的 WAV 音频")
    with lock:
        folder=root/uuid.uuid4().hex
        folder.mkdir()
        try:
            (folder/"voice.wav").write_bytes(data)
            write_role(folder,name,text,instruction=instruction.strip())
        except Exception:
            (folder/"voice.wav").unlink(missing_ok=True)
            (folder/"role.tmp").unlink(missing_ok=True)
            folder.rmdir()
            raise
        return {"id":folder.name}

@router.get("/{key}")
def audio_file(key:str):
    return FileResponse(path_for(key)/"voice.wav",media_type="audio/wav")

@router.patch("/{key}")
def rename(key:str,name:str=Form(),x_breeze:str=Header()):
    check(x_breeze)
    with lock:
        folder=path_for(key)
        metadata=json.loads((folder/"role.json").read_text(encoding="utf8"))
        metadata["name"]=name
        write_role(folder,**metadata)
    return {"ok":True}

@router.delete("/{key}")
def remove(key:str,x_breeze:str=Header()):
    check(x_breeze)
    with lock:
        trash=root/"回收站"
        trash.mkdir(exist_ok=True)
        path_for(key).rename(trash/key)
    return {"ok":True}

@router.post("/folder")
def folder(x_breeze:str=Header()):
    check(x_breeze)
    os.startfile(str(root))
    return {"ok":True}

# Portable role archives contain only the saved metadata and reference WAV.
MAX_ARCHIVE = 256 * 1024 * 1024
MAX_ROLES = 500


def bundle_metadata(raw):
    if len(raw) > 256 * 1024:
        raise ValueError
    m = json.loads(raw.decode("utf-8-sig"))
    if not isinstance(m, dict):
        raise ValueError
    fields = {k: m.get(k, "") for k in ("name", "text", "instruction")}
    if not all(isinstance(v, str) for v in fields.values()):
        raise ValueError
    fields["name"] = fields["name"].strip()
    if not 0 < len(fields["name"]) <= 48 or not fields["text"].strip():
        raise ValueError
    if isinstance(m.get("seed"), int):
        fields["seed"] = m["seed"]
    return fields


@router.post("/export")
def export_roles(x_breeze: str = Header(), key: str = Form("")):
    check(x_breeze)
    buf = io.BytesIO()
    with lock:
        keys = [key] if key else [r["id"] for r in all_roles()]
        if not 1 <= len(keys) <= MAX_ROLES:
            raise HTTPException(400, "每次可导出 1 至 500 个角色")
        try:
            with zipfile.ZipFile(buf, "w") as z:
                for k in keys:
                    directory = path_for(k)
                    for part in ("role.json", "voice.wav"):
                        f = directory / part
                        if f.resolve() != root.resolve() / k / part or not f.is_file():
                            raise ValueError
                        if buf.tell() + f.stat().st_size > MAX_ARCHIVE:
                            raise HTTPException(413, "角色包超过 256 MB，请分开导出")
                        z.write(f, k + "/" + part)
        except (ValueError, OSError) as exc:
            raise HTTPException(400, "角色文件缺失或无法读取，请检查角色文件夹") from exc
    if buf.tell() > MAX_ARCHIVE:
        raise HTTPException(413, "角色包超过 256 MB，请分开导出")
    return Response(buf.getvalue(), media_type="application/zip",
                    headers={"Cache-Control":"no-store","Content-Disposition":"attachment; filename=VoxTrace.zip"})


def read_bundle(stream, stage):
    with zipfile.ZipFile(stream) as z:
        entries = z.infolist()
        names = {item.filename for item in entries}
        ids = {name.split("/")[0] for name in names}
        if not 1 <= len(ids) <= MAX_ROLES or len(entries) != len(names):
            raise ValueError
        expected = {k + "/" + part for k in ids for part in ("role.json", "voice.wav")}
        if names != expected or not all(re.fullmatch("[0-9a-f]{32}", k) for k in ids):
            raise ValueError
        if sum(item.file_size for item in entries) > MAX_ARCHIVE:
            raise ValueError
        for k in sorted(ids):
            if z.getinfo(k + "/role.json").file_size > 256 * 1024:
                raise ValueError
            meta = bundle_metadata(z.read(k + "/role.json"))
            directory = stage / k
            directory.mkdir()
            audio = directory / "voice.wav"
            with z.open(k + "/voice.wav") as src, audio.open("wb") as dst:
                shutil.copyfileobj(src, dst)
            with wave.open(str(audio), "rb") as wav:
                frames = wav.getnframes()
                if not frames:
                    raise ValueError
                wav.setpos(frames - 1)
                if len(wav.readframes(1)) != wav.getsampwidth() * wav.getnchannels():
                    raise ValueError
            yield directory, meta


@router.post("/import")
def import_roles(archive: UploadFile, x_breeze: str = Header()):
    check(x_breeze)
    if archive.size and archive.size > MAX_ARCHIVE:
        raise HTTPException(413, "请选择不超过 256 MB 的角色包")
    with tempfile.TemporaryDirectory(dir=root, prefix=".import-") as temp:
        try:
            staged = list(read_bundle(archive.file, Path(temp)))
        except (ValueError, RuntimeError, zipfile.BadZipFile, wave.Error, EOFError,
                zlib.error, struct.error, OverflowError) as exc:
            raise HTTPException(400, "角色包损坏或格式不符，请选择声迹导出的 ZIP") from exc
        with lock:
            existing = {v["name"].casefold(): v for v in all_roles()}
            added = []
            renamed = skipped = 0
            try:
                for source, meta in staged:
                    base = meta["name"]
                    name = base
                    i = 1
                    while name.casefold() in existing:
                        other = existing[name.casefold()]
                        audio = root / other["id"] / "voice.wav"
                        if (other["text"] == meta["text"] and other["instruction"] == meta["instruction"]
                                and audio.is_file() and filecmp.cmp(source/"voice.wav", audio, shallow=False)):
                            skipped += 1
                            break
                        i += 1
                        suffix = f" ({i})"
                        name = base[:48-len(suffix)] + suffix
                    else:
                        dest = root / source.name
                        if dest.exists() or (root / "回收站" / source.name).exists():
                            dest = root / uuid.uuid4().hex
                        meta["name"] = name
                        (source/"role.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf8")
                        source.rename(dest)
                        added.append((source, dest))
                        existing[name.casefold()] = dict(meta, id=dest.name)
                        renamed += int(name != base)
            except Exception:
                for source, dest in reversed(added):
                    dest.rename(source)
                raise
    return {"added":len(added),"renamed":renamed,"skipped":skipped}
