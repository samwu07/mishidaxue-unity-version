"""Extract an sfnt face from the current machine's TTC for Unity font import."""
import struct
from pathlib import Path
src=Path('C:/Windows/Fonts/msyh.ttc').read_bytes()
start=struct.unpack_from('>I',src,12)[0]
count=struct.unpack_from('>H',src,start+4)[0]
out=bytearray(src[start:start+12+count*16])
head=None
for i in range(count):
    entry=12+i*16
    tag,checksum,offset,length=struct.unpack_from('>4sIII',src,start+entry)
    while len(out)%4:out.append(0)
    destination=len(out)
    block=bytearray(src[offset:offset+length])
    if tag==b'head':
        block[8:12]=b'\0'*4;head=destination
    out+=block
    struct.pack_into('>4sIII',out,entry,tag,checksum,destination,length)
while len(out)%4:out.append(0)
checksum=sum(struct.unpack('>'+str(len(out)//4)+'I',out))&0xffffffff
struct.pack_into('>I',out,head+8,(0xB1B0AFBA-checksum)&0xffffffff)
target=Path(__file__).resolve().parents[1]/'Assets/Game/Chinese.ttf'
target.write_bytes(out)
print('Font extracted:',len(out),'bytes')
