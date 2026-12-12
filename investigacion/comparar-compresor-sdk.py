"""Compare the pinned MT80 Android compressor against Python zlib, offline.

Usage: python comparar-compresor-sdk.py native.so raster.bin output.zlib [deps_dir]
Requires unicorn and pyelftools. Does not connect to or print on the MT80.
The native library and document raster are local inputs, not bundled here.
"""
import sys, struct, zlib, hashlib
from pathlib import Path
if len(sys.argv) not in (4, 5):
    raise SystemExit(__doc__)
if len(sys.argv) == 5:
    sys.path.insert(0, sys.argv[4])
native_path = Path(sys.argv[1])
if hashlib.sha256(native_path.read_bytes()).hexdigest() != '25a908623b549f98256c7fb1a682c7bff42528882e4992587211a8bea3a369c6':
    raise SystemExit('Unexpected SDK library: emulator entry points belong to the pinned ARMv7 binary.')
from unicorn import Uc, UC_ARCH_ARM, UC_MODE_THUMB, UC_HOOK_CODE
from unicorn.arm_const import *
from elftools.elf.elffile import ELFFile

BASE, STACK, HEAP, IMPORTS = 0x100000, 0x200000, 0x400000, 0x300000
u = Uc(UC_ARCH_ARM, UC_MODE_THUMB)
u.reg_write(UC_ARM_REG_C1_C0_2, 0xf << 20)
u.reg_write(UC_ARM_REG_FPEXC, 0x40000000)
u.mem_map(BASE, 0x20000)
u.mem_map(STACK, 0x10000)
u.mem_map(IMPORTS, 0x10000)
u.mem_map(HEAP, 0x1000000)
heap_next = HEAP + 0x400000
allocs = {}
def alloc(n):
    global heap_next
    p = heap_next
    heap_next += (n + 15) & ~15
    allocs[p] = n
    return p
def word(p): return struct.unpack('<I', u.mem_read(p, 4))[0]
def put(p, value): u.mem_write(p, struct.pack('<I', value & 0xffffffff))
hooks = {}
with native_path.open('rb') as f:
    elf = ELFFile(f)
    for seg in elf.iter_segments():
        if seg['p_type'] == 'PT_LOAD': u.mem_write(BASE + seg['p_vaddr'], seg.data())
    symbols = elf.get_section_by_name('.dynsym')
    for sec in elf.iter_sections():
        if sec['sh_type'] != 'SHT_REL': continue
        for r in sec.iter_relocations():
            p, kind = BASE + r['r_offset'], r['r_info_type']
            if kind == 23: put(p, word(p) + BASE)
            elif kind in (21, 22):
                sym = symbols.get_symbol(r['r_info_sym'])
                if sym['st_value']: address = BASE + sym['st_value']
                else:
                    address = IMPORTS + 16 * (len(hooks) + 1)
                    hooks[address] = sym.name
                    u.mem_write(address, b'\x70\x47')
                put(p, address | 1)
def hook(uc, address, size, userdata):
    name = hooks.get(address)
    if name is None: return
    a, b, c = [uc.reg_read(r) for r in (UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2)]
    result = 0
    if name == 'malloc': result = alloc(a)
    elif name == 'free': pass
    elif name == 'memcpy': uc.mem_write(a, bytes(uc.mem_read(b,c))); result = a
    elif name == 'memset': uc.mem_write(a, bytes([b & 255])*c); result = a
    elif name == 'memcmp':
        x,y = bytes(uc.mem_read(a,c)),bytes(uc.mem_read(b,c))
        result = (x>y)-(x<y)
    elif name == '__strlen_chk':
        while uc.mem_read(a+result,1) != b'\0': result += 1
    else: raise RuntimeError('Unimplemented import '+name)
    uc.reg_write(UC_ARM_REG_R0, result & 0xffffffff)
    uc.reg_write(UC_ARM_REG_PC, uc.reg_read(UC_ARM_REG_LR))
u.hook_add(UC_HOOK_CODE, hook, begin=IMPORTS, end=IMPORTS+0xffff)
data = Path(sys.argv[2]).read_bytes()
if not data or len(data) > 0xf0000:
    raise SystemExit('Raster must contain between 1 and 983040 bytes for this emulator memory layout.')
src, dst, length = HEAP, HEAP+0x100000, HEAP+0x300000
u.mem_write(src,data)
put(length,0x100000)
sp = STACK+0xf000
put(sp,10)
u.reg_write(UC_ARM_REG_SP,sp)
u.reg_write(UC_ARM_REG_LR,IMPORTS|1)
for reg,value in zip((UC_ARM_REG_R0,UC_ARM_REG_R1,UC_ARM_REG_R2,UC_ARM_REG_R3),(dst,length,src,len(data))): u.reg_write(reg,value)
try: u.emu_start(BASE+0x5e51,IMPORTS,timeout=60000000)
except Exception:
    print('Emulator stopped at',hex(u.reg_read(UC_ARM_REG_PC)))
    raise
status=u.reg_read(UC_ARM_REG_R0)
out=bytes(u.mem_read(dst,word(length)))
assert status == 0, status
assert zlib.decompress(out)==data
Path(sys.argv[3]).write_bytes(out)
print({'sdk_compressed':len(out),'header':out[:2].hex(),'roundtrip':True,'zlib_python':len(zlib.compress(data,level=6,wbits=10)),'identical_to_python':out==zlib.compress(data,level=6,wbits=10)})
