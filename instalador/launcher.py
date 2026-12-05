import os
import sys
import marshal

# Executa o codigo original recuperado do instalador (Python 3.11).
base = getattr(sys, "_MEIPASS", os.path.dirname(os.path.abspath(__file__)))
code_path = os.path.join(base, "instalador_code.pyc")
with open(code_path, "rb") as f:
    code = marshal.loads(f.read())

globals_dict = {
    "__name__": "__main__",
    "__file__": os.path.join(base, "instalador.py"),
    "__builtins__": __builtins__,
}
exec(code, globals_dict)
