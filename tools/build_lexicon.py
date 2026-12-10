"""Gera data/<lang>.tsv (palavra<TAB>frequencia) a partir das listas
FrequencyWords (hermitdave, CC-BY-SA 4.0). Uso:
  python -I tools/build_lexicon.py <pt_br_full.txt> <en_full.txt> <saida_dir> [max_palavras]
"""
import re, sys, unicodedata, os

def base(w):
    s = unicodedata.normalize('NFD', w)
    return ''.join(c for c in s if unicodedata.category(c) != 'Mn')

def read(path, allowed):
    rx = re.compile(r'^[' + allowed + r']+$')
    out = {}
    with open(path, encoding='utf-8') as f:
        for line in f:
            parts = line.split()
            if len(parts) != 2 or not parts[1].isdigit():
                continue
            w, n = parts[0], int(parts[1])
            if rx.match(w):
                out[w] = out.get(w, 0) + n
    return out

def drop_unaccented_variants(words, ratio=20):
    by_base = {}
    for w, n in words.items():
        by_base.setdefault(base(w), []).append((n, w))
    for b, lst in by_base.items():
        if b in words and len(lst) > 1:
            best = max(n for n, w in lst if w != b)
            if best >= ratio * words[b]:
                del words[b]

PT_SINGLE = {'a', 'à', 'e', 'é', 'o', 'ó', 'ô', 'y'}
EN_SINGLE = {'a', 'i'}

def pt(path):
    w = read(path, 'a-záàâãéêíóôõúüç')
    w = {k: v for k, v in w.items() if len(k) > 1 or k in PT_SINGLE}
    w.pop('y', None)
    drop_unaccented_variants(w)
    return w

# contracao -> (fragmento-raiz usado como frequencia, fator)
EN_CONTRACTIONS = {
    "don't": ('don', 1.0), "isn't": ('isn', 1.0), "didn't": ('didn', 1.0),
    "doesn't": ('doesn', 1.0), "wasn't": ('wasn', 1.0), "couldn't": ('couldn', 1.0),
    "wouldn't": ('wouldn', 1.0), "shouldn't": ('shouldn', 1.0), "aren't": ('aren', 1.0),
    "weren't": ('weren', 1.0), "hasn't": ('hasn', 1.0), "haven't": ('haven', 1.0),
    "hadn't": ('hadn', 1.0), "can't": ('can', 0.25), "won't": ('won', 0.6),
    "I'm": ('i', 0.15), "it's": ('it', 0.25), "that's": ('that', 0.2),
    "you're": ('re', 0.35), "we're": ('re', 0.2), "they're": ('re', 0.15),
    "I'll": ('ll', 0.3), "you'll": ('ll', 0.2), "we'll": ('ll', 0.15),
    "I've": ('ve', 0.35), "you've": ('ve', 0.25), "we've": ('ve', 0.15),
    "I'd": ('d', 0.3), "you'd": ('d', 0.2), "let's": ('let', 0.3),
    "what's": ('what', 0.15), "he's": ('he', 0.15), "she's": ('she', 0.15),
    "there's": ('there', 0.15),
}
EN_FRAGMENTS = {'t', 's', 'll', 're', 've', 'm', 'd', 'don', 'isn', 'didn', 'doesn',
                'wasn', 'couldn', 'wouldn', 'shouldn', 'aren', 'weren', 'hasn',
                'haven', 'hadn', 'im', 'dont', 'didnt', 'doesnt', 'isnt', 'cant',
                'wont', 'thats', 'youre', 'ive', 'ill', 'id', 'lets'}

def en(path):
    w = read(path, 'a-z')
    extra = {}
    for c, (frag, fac) in EN_CONTRACTIONS.items():
        extra[c] = max(1, int(w.get(frag, 1000) * fac))
    w = {k: v for k, v in w.items()
         if k not in EN_FRAGMENTS and (len(k) > 1 or k in EN_SINGLE)}
    if 'i' in w:
        w['I'] = w.pop('i')
    w.update(extra)
    return w

MAX_WORDS = 120000

def write(words, path):
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        for k, v in sorted(words.items(), key=lambda kv: (-kv[1], kv[0]))[:MAX_WORDS]:
            f.write(f'{k}\t{v}\n')
    print(path, len(words))

if __name__ == '__main__':
    pt_in, en_in, out = sys.argv[1:4]
    if len(sys.argv) > 4:
        MAX_WORDS = int(sys.argv[4])
    write(pt(pt_in), os.path.join(out, 'pt-BR.tsv'))
    write(en(en_in), os.path.join(out, 'en.tsv'))
