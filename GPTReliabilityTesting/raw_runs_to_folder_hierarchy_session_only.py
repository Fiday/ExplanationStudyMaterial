#!/usr/bin/env python3
"""Compatibility entry point. Use project.py export --help for options."""
import sys
from project import safe_main
if __name__ == "__main__":
    raise SystemExit(safe_main(["export", *sys.argv[1:]]))
