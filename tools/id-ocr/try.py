import json, sys, time
from reader import CardReader
r = CardReader()
for side, path in [("FRONT", sys.argv[1]), ("BACK", sys.argv[2])]:
    t = time.time(); out = r.read(open(path, "rb").read(), side)
    print(side, f"{time.time()-t:.1f}s", json.dumps(out["fields"], ensure_ascii=False, indent=1))
