// SPDX-License-Identifier: GPL-2.0-or-later
#include "frame.hpp"
#include <cassert>
#include <iostream>
using namespace native_razer;
int main() {
    std::vector<Rgb> keys(132,{1,2,3});
    keys[131]={0x12,0x34,0x56};
    auto k=encode(0x1532,0x0203,keys);
    assert(k.size()==7 && k[0][6]==70 && k[0][7]==3 && k[0][8]==11);
    assert(k[0][9]==255 && k[0][10]==0 && k[0][12]==21);
    assert(k[0][13]==1 && k[0][14]==2 && k[0][15]==3);
    assert(k[5][10]==5 && k[5][76]==0x12 && k[5][77]==0x34 && k[5][78]==0x56);
    assert(k[6][7]==3 && k[6][8]==10 && k[6][9]==5 && k[6][10]==0);
    auto m=encode(0x1532,0x0067,{{1,2,3},{4,5,6},{7,8,9}});
    assert(m.size()==2 && m[0][6]==14 && m[0][7]==15 && m[0][8]==3);
    assert(m[0][13]==2 && m[0][14]==1 && m[0][22]==9);
    assert(m[1][7]==15 && m[1][8]==2 && m[1][11]==8);
    for (const auto& reports : {k,m}) for (const auto& p : reports) {
        Byte crc=0; for(unsigned i=3;i<90;++i) crc^=p[i];
        assert(crc==0 && p[0]==0 && p[2]==0x3f && p[90]==0);
    }
    bool rejected=false; try { encode(0x1532,0x9999,{}); } catch(const std::invalid_argument&) { rejected=true; }
    assert(rejected);
    rejected=false; try { encode(0x1532,0x0203,{}); } catch(const std::invalid_argument&) { rejected=true; }
    assert(rejected);
    std::cout<<"PASS: keyboard rows, mouse zones, mode commands, CRC, allowlist and size checks\n";
}
