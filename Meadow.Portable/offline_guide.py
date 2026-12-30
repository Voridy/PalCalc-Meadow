"""Make the standalone version of the illustrated README for the Windows artifact."""
import base64
import json
from pathlib import Path
import re
import sys


def bundle(root, target):
    guide = (root / 'docs/Meadow-10.2-Guide.html').read_text(encoding='utf-8')
    tracked = (root / 'Meadow.Portable/SourceFiles.txt').read_text(encoding='utf-8').splitlines()
    # Keep every technical link usable when the player only has the HTML file.
    snippets = {}
    for name in set(re.findall(r'data-text="([^"]+)"', guide)):
        if name in tracked:
            snippets[name] = (root / name).read_text(encoding='utf-8')
        else:
            items = [p[len(name)+1:] for p in tracked if p.startswith(name + '/')]
            if not items:
                raise ValueError(f'Missing guide link to {name}')
            snippets[name] = '\n'.join(items)
    for name in tracked:
        if name.startswith('docs/meadow/') and name.endswith(('.webp', '.gif')):
            data = base64.b64encode((root / name).read_bytes()).decode('ascii')
            guide = guide.replace('"../' + name + '"', f'"data:image/{Path(name).suffix[1:]};base64,{data}"')
    payload = json.dumps(snippets, ensure_ascii=False).replace('<', r'\u003c')
    if 'const snippets={}' not in guide or 'src="../' in guide:
        raise ValueError('Check the offline guide template and local images')
    guide = guide.replace('const snippets={}', 'const snippets=' + payload, 1)
    target.write_text(guide, encoding='utf-8')


if __name__ == '__main__':
    bundle(Path(__file__).resolve().parents[1], Path(sys.argv[1]))
