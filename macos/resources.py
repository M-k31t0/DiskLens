"""Bundle the shared offline user interface and the pinned update public key."""
import base64
import pathlib
import re
import sys

assets = pathlib.Path(sys.argv[1])
src = pathlib.Path("src")
css = (src / "styles.css").read_text(encoding="utf8")
js = "\n".join((src / name).read_text(encoding="utf8") for name in ("caption-catalog.js", "folder-captions.js", "app.js"))
html = (src / "index.html").read_text(encoding="utf8")

# WebKit before Safari 17.5 lacks light-dark(). Use equivalent media queries.
light, dark = [], []
while "light-dark(" in css:
    start = css.index("light-dark(")
    left = start + len("light-dark(")
    level = 0
    for i in range(left, len(css)):
        if css[i] == "(":
            level += 1
        elif css[i] == ")":
            if level == 0:
                break
            level -= 1
        elif css[i] == "," and level == 0:
            comma = i
    key = "--mac-color-" + str(len(light))
    light.append(key + ":" + css[left:comma])
    dark.append(key + ":" + css[comma + 1:i])
    css = css[:start] + "var(" + key + ")" + css[i + 1:]
css += "\n:root{" + ";".join(light) + "}\n@media(prefers-color-scheme:dark){:root{" + ";".join(dark) + "}}"
css += "\n#disklens-win{font-family:-apple-system,'Hiragino Sans',sans-serif}#dl-updates::backdrop{-webkit-backdrop-filter:blur(5px)}"
css = css.replace("mask:radial-gradient", "-webkit-mask:radial-gradient")
page = html.replace("/*STYLES*/", css).replace("/*SCRIPT*/", js)
(assets / "interface.html").write_text(page, encoding="utf8")

# PKCS#1 RSAPublicKey, using the same 3072-bit verification key as Windows.
key_source = (src / "UpdatePackage.cs").read_text(encoding="utf8")
modulus = base64.b64decode(re.search(r'PublicModulus="([^"]+)"', key_source)[1], validate=True)
assert len(modulus) == 384 and modulus[0] >= 128
der = bytes.fromhex("3082018a0282018100") + modulus + bytes.fromhex("0203010001")
(assets / "update-key.der").write_bytes(der)
