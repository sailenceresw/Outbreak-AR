# Where things are. MAKEHUMAN and MPFB_TARGETS point at clones of the two public MakeHuman repositories.
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..')) + '/'
OUT = os.environ.get('ART_OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out', ''))
os.makedirs(OUT, exist_ok=True)
sys.path.insert(0, os.path.dirname(__file__))
