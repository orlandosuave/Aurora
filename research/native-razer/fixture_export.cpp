// SPDX-License-Identifier: GPL-2.0-or-later
#include "frame.hpp"
#include <iomanip>
#include <iostream>
using namespace native_razer;
int main() {
    std::vector<Rgb> keyboard(132);
    for (unsigned i=0;i<keyboard.size();++i)
        keyboard[i]={static_cast<Byte>(i),static_cast<Byte>(i*3),static_cast<Byte>(255-i)};
    for (unsigned pid : {0x0203u,0x0067u}) {
        auto reports=encode(0x1532,pid,pid==0x0203?keyboard:std::vector<Rgb>{{1,2,3},{4,5,6},{7,8,9}});
        for (const auto& report:reports) {
            std::cout<<std::hex<<std::setfill('0')<<std::setw(4)<<pid<<" ";
            for (Byte b:report) std::cout<<std::setw(2)<<static_cast<unsigned>(b);
            std::cout<<"\n";
        }
    }
}
