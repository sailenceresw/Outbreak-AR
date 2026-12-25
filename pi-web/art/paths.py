# Where things are. MAKEHUMAN and MPFB_TARGETS point at clones of the two public MakeHuman repositories.
import os, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..')) + '/'
OUT = os.environ.get('ART_OUT', '/tmp/outbreak-art/'); os.makedirs(OUT, exist_ok=True)
sys.path.insert(0, os.path.dirname(__file__))
