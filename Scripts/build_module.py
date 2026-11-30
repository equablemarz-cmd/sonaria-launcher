"""Builds a module zip: every file of the base zip, with the files under an overlay folder put
over the top (and any new ones added). Usage: build_module.py BASE.zip OVERLAY_DIR OUT.zip"""
import os
import sys
import zipfile


def main(base, overlay, out):
    over = {}
    for root, _, names in os.walk(overlay):
        for name in names:
            path = os.path.join(root, name)
            over[os.path.relpath(path, overlay).replace(os.sep, "/")] = path
    changed, added = [], []
    with zipfile.ZipFile(base) as zin, zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as zout:
        for info in zin.infolist():
            data = zin.read(info.filename)
            path = over.pop(info.filename, None)
            if path is not None:
                with open(path, "rb") as f:
                    new = f.read()
                if new != data:
                    changed.append(info.filename)
                data = new
            entry = zipfile.ZipInfo(info.filename, info.date_time)
            entry.external_attr, entry.create_system = info.external_attr, info.create_system
            entry.compress_type = info.compress_type
            zout.writestr(entry, data)
        for name, path in sorted(over.items()):
            with open(path, "rb") as f:
                zout.writestr(zipfile.ZipInfo(name), f.read(), zipfile.ZIP_DEFLATED)
            added.append(name)
    with zipfile.ZipFile(out) as z:
        if z.testzip() is not None:
            raise SystemExit("the zip that was built is damaged")
    print("changed:", ", ".join(changed) or "nothing")
    print("added:", ", ".join(added) or "nothing")
    if not changed and not added:
        raise SystemExit("nothing differs from the base zip - nothing to release")


if __name__ == "__main__":
    main(*sys.argv[1:4])
