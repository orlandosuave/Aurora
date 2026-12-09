// SPDX-License-Identifier: GPL-2.0-or-later
#include "transport.hpp"
#include <iostream>
#include <atomic>
#include <functional>
using namespace native_razer;
int passed = 0;
void check(bool value, const char* label) {
    if (!value) throw std::runtime_error(label);
    ++passed;
}
template<class F> void rejects(F f, const char* label) {
    bool rejected=false;
    try { f(); } catch (const std::exception&) { rejected=true; }
    check(rejected,label);
}
struct State {
    std::vector<Report> reports;
    int fail_at=-1, lose_at=-1, throw_at=-1;
    bool owned=true, closed=false;
};
class Mock final : public ExclusiveTransport {
    Endpoint endpoint_;
    State& state_;
public:
    Mock(Endpoint endpoint, State& state):endpoint_(std::move(endpoint)),state_(state){}
    ~Mock() override {state_.closed=true;}
    const Endpoint& endpoint() const noexcept override {return endpoint_;}
    bool owns_device() const noexcept override {
        return state_.owned && static_cast<int>(state_.reports.size()) != state_.lose_at;
    }
    int send_feature(const Report& report) override {
        int index=static_cast<int>(state_.reports.size());
        state_.reports.push_back(report);
        if(index==state_.throw_at) throw std::runtime_error("mock transport failure");
        return index==state_.fail_at?90:91;
    }
};
int main() {
    const Endpoint key{0x1532,0x0203,2,1,2,"keyboard"};
    const Endpoint mouse{0x1532,0x0067,0,1,2,"mouse"};
    auto wrong=key; wrong.interface_number=0;
    auto wrong_usage=key; wrong_usage.usage=6;
    auto duplicate=key; duplicate.path="second keyboard";
    check(matches(key)&&matches(mouse),"supported endpoints");
    check(!matches(wrong)&&!matches(wrong_usage),"wrong interface/usage");
    check(select({wrong,key,mouse},key.pid).path==key.path,"exact selection");
    rejects([&]{select({wrong},key.pid);},"missing endpoint");
    rejects([&]{select({key,duplicate},key.pid);},"ambiguous selection");
    check(select({key,duplicate},key.pid,duplicate.path).path==duplicate.path,"explicit selection");
    rejects([&]{select({key},key.pid,"absent");},"absent explicit selection");
    State denied; denied.owned=false;
    rejects([&]{FrameSession s(std::make_unique<Mock>(key,denied));},"no ownership");
    check(denied.closed,"denied transport closed");
    State invalid;
    rejects([&]{FrameSession s(std::make_unique<Mock>(wrong,invalid));},"wrong identity");
    State good;
    { FrameSession s(std::make_unique<Mock>(key,good));
      rejects([&]{s.update({});},"invalid size");
      check(good.reports.empty(),"no partial writes from invalid frame");
      std::vector<Rgb> a(132,{1,2,3}),b(132,{4,5,6});
      std::thread t1([&]{s.update(a);}),t2([&]{s.update(b);});
      t1.join();t2.join();
      auto first=encode(key.vid,key.pid,a), second=encode(key.vid,key.pid,b);
      std::vector<Report> ab=first,ba=second;
      ab.insert(ab.end(),second.begin(),second.end());
      ba.insert(ba.end(),first.begin(),first.end());
      check(good.reports==ab||good.reports==ba,"concurrent frames serialized without interleave");
    }
    check(good.closed,"normal close");
    State m;
    {FrameSession s(std::make_unique<Mock>(mouse,m));
     s.update({{1,2,3},{4,5,6},{7,8,9}});
     check(m.reports==encode(mouse.vid,mouse.pid,{{1,2,3},{4,5,6},{7,8,9}}),"mouse reports");}
    for(int failure=0;failure<3;++failure) {
        State state;
        if(failure==0) state.fail_at=2;
        if(failure==1) state.lose_at=2;
        if(failure==2) state.throw_at=2;
        FrameSession session(std::make_unique<Mock>(key,state));
        rejects([&]{session.update(std::vector<Rgb>(132,{1,2,3}));},"failure rejects frame");
        check(state.closed,"fault closes transport");
        check(state.reports.size()==(failure==1?2:3),"no further reports after failure");
        auto n=state.reports.size();
        rejects([&]{session.update(std::vector<Rgb>(132,{1,2,3}));},"fault requires reopen");
        check(state.reports.size()==n,"no writes on faulted session");
    }
    std::cout<<"PASS: "<<passed<<" transport assertions; no physical HID access\n";
}
