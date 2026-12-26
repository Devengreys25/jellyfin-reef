// Which words go together in film subtitles: how many times each pair and each three words in a row are said, for one
// language. Reads text (one sentence a line) twice and writes a table small enough to download, that Phrases.cs reads.
//   phrases count <language> < text > words.txt                      every word and how many times it is said
//   phrases build words.txt out.bin <most entries> <language> < text
// A table: "PHR1", the words read (8 bytes), the slots (4 bytes), then a slot of 4 bytes for each entry: 24 bits that
// tell it from the others and 8 for how many times, on a scale of eighths of a power of two. Where an entry goes, and its
// 24 bits, come from its words: no list of words is needed.
#include <algorithm>
#include <clocale>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cwctype>
#include <fstream>
#include <iostream>
#include <string>
#include <unordered_map>
#include <vector>
using namespace std;
typedef uint64_t u64; typedef uint32_t u32;

static u64 mix(u64 x) { x ^= x >> 30; x *= 0xbf58476d1ce4e5b9ULL; x ^= x >> 27; x *= 0x94d049bb133111ebULL; return x ^ (x >> 31); }
static u64 word(const string& s) { u64 h = 0xcbf29ce484222325ULL; for (unsigned char c : s) { h ^= c; h *= 0x100000001b3ULL; } return mix(h); }
static u64 join(u64 a, u64 b) { return mix(a * 3 + b * 0x9e3779b97f4a7c15ULL + 1); }

static void put(string& o, u32 c) {
    if (c < 0x80) o += char(c); else if (c < 0x800) { o += char(0xc0 | c >> 6); o += char(0x80 | (c & 63)); }
    else if (c < 0x10000) { o += char(0xe0 | c >> 12); o += char(0x80 | (c >> 6 & 63)); o += char(0x80 | (c & 63)); }
    else { o += char(0xf0 | c >> 18); o += char(0x80 | (c >> 12 & 63)); o += char(0x80 | (c >> 6 & 63)); o += char(0x80 | (c & 63)); }
}

// Italian subtitles often write an accent as an apostrophe: "e'" is "è", "perche'" "perché", "citta'" "città". Not "po'" or "sta'".
static bool italian = false;
static string accented(const string& w) {
    static const unordered_map<string, string> small = {{"e", "è"}, {"piu", "più"}, {"puo", "può"}, {"gia", "già"}, {"cio", "ciò"}, {"giu", "giù"}, {"si", "sì"}, {"la", "là"}, {"li", "lì"}, {"ne", "né"}};
    if (w.size() < 4) { auto f = small.find(w); return f == small.end() ? w + "'" : f->second; }
    string stem = w.substr(0, w.size() - 1);
    switch (w.back()) {
        case 'a': return stem + "à"; case 'i': return stem + "ì"; case 'o': return stem + "ò"; case 'u': return stem + "ù";
        case 'e': return stem + (w.size() > 4 && w.compare(w.size() - 3, 3, "che") == 0 ? "é" : "è"); default: return w + "'";
    }
}

// The words of a line: letters in lower case, an apostrophe closing its word ("l'" "ha"), any number as "#", the end of a
// sentence as ".". The same rules as Phrases.Words.
template <class F> static void words(const string& l, F each) {
    string w; bool number = false, ended = true;
    auto close = [&] { if (!w.empty()) { each(number ? string("#") : w); w.clear(); number = false; ended = false; } };
    for (size_t i = 0; i < l.size();) {
        unsigned char b = l[i]; u32 c; int n;
        if (b < 0x80) { c = b; n = 1; } else if (b >> 5 == 6) { c = b & 31; n = 2; } else if (b >> 4 == 14) { c = b & 15; n = 3; } else if (b >> 3 == 30) { c = b & 7; n = 4; } else { i++; continue; }
        if (i + n > l.size()) break;
        for (int k = 1; k < n; k++) c = c << 6 | (l[i + k] & 63);
        i += n;
        if (c >= '0' && c <= '9') { if (!w.empty() && !number) close(); number = true; w += '#'; }
        else if (c < 128 ? (c | 32) >= 'a' && (c | 32) <= 'z' : iswalpha(c)) { if (number) close(); put(w, towlower(c)); }
        else if (c == '\'' || c == 0x2019) { if (!w.empty() && !number) { bool in = i < l.size() && (isalpha((unsigned char)l[i]) || (unsigned char)l[i] >= 0xc3); w = italian && !in ? accented(w) : w + "'"; } close(); }
        else { close(); if ((c == '.' || c == '!' || c == '?' || c == 0x2026 || c == ';' || c == ':') && !ended) { each(string(".")); ended = true; } }
    }
    close(); if (!ended) each(string("."));
}

int main(int argc, char** argv) {
    ios::sync_with_stdio(false); if (!setlocale(LC_ALL, "C.UTF-8")) { cerr << "no locale\n"; return 1; }
    string mode = argc > 1 ? argv[1] : "", l; italian = argc > 2 && string(argv[argc - 1]) == "it";
    if (mode == "count") {
        unordered_map<string, u32> n; n.reserve(1 << 23);
        while (getline(cin, l)) words(l, [&](const string& w) { n[w]++; });
        vector<pair<u32, string>> v; for (auto& x : n) if (x.second >= 5) v.push_back({x.second, x.first});
        sort(v.rbegin(), v.rend()); if (v.size() > 250000) v.resize(250000);
        for (auto& x : v) cout << x.first << ' ' << x.second << '\n';
        return 0;
    }
    if (mode != "build" || argc < 6) return 1;
    unordered_map<string, u32> id; vector<pair<u64, u32>> known(1); id.reserve(1 << 19);
    { ifstream f(argv[2]); u32 c; string w; while (f >> c >> w) { id[w] = known.size(); known.push_back({word(w), c}); } }
    size_t most = strtoull(argv[4], 0, 10); u64 total = 0;
    // Pairs and threes in 32 heaps on disk, each counted on its own in memory.
    const int H = 32; vector<FILE*> heap(H); string base = string(argv[3]) + ".heap";
    for (int i = 0; i < H; i++) heap[i] = fopen((base + to_string(i)).c_str(), "wb+");
    auto keep = [&](u64 k) { fwrite(&k, 8, 1, heap[mix(k) >> 59]); };
    u64 a = 0, b = 0;
    while (getline(cin, l)) words(l, [&](const string& w) {
        auto f = id.find(w); u64 c = f == id.end() ? 0 : f->second; total++;
        if (b && c) { keep(b << 20 | c); if (a) keep(a << 40 | b << 20 | c); }
        a = b; b = c;
    });
    vector<pair<u32, u64>> all; u64 pairs = 0;
    for (int i = 0; i < H; i++) {
        long long size = ftello(heap[i]); vector<u64> v(size / 8); rewind(heap[i]);
        if (fread(v.data(), 8, v.size(), heap[i]) != v.size()) return 1;
        fclose(heap[i]); remove((base + to_string(i)).c_str()); sort(v.begin(), v.end());
        for (size_t s = 0; s < v.size();) { size_t e = s; while (e < v.size() && v[e] == v[s]) e++; bool three = v[s] >> 40; if (e - s >= (three ? 3u : 2u)) all.push_back({u32(e - s), v[s]}); s = e; }
    }
    // The most said first, and a pair before three words said as often. A three is no use without its first two.
    size_t room = most - known.size();
    if (all.size() > room) { nth_element(all.begin(), all.begin() + room, all.end(), [](auto& x, auto& y) { u64 p = u64(x.first) * (x.second >> 40 ? 2 : 3), q = u64(y.first) * (y.second >> 40 ? 2 : 3); return p != q ? p > q : x.second < y.second; }); all.resize(room); }
    u32 least = ~0u; for (auto& x : all) { least = min(least, x.first); pairs += !(x.second >> 40); }
    u32 slots = u32((all.size() + known.size()) / 0.85) + 1; vector<u32> t(slots); size_t clash = 0;
    auto store = [&](u64 h, u32 c) {
        u32 at = u32((unsigned __int128)h * slots >> 64), mark = u32(h & 0xffffff); if (!mark) mark = 1; u32 q = min(255u, u32(lround(8 * log2(double(c)))) + 1);
        while (t[at]) { if (t[at] >> 8 == mark) { clash++; return; } at = at + 1 == slots ? 0 : at + 1; }
        t[at] = mark << 8 | q;
    };
    for (size_t i = 1; i < known.size(); i++) store(known[i].first, known[i].second);
    sort(all.rbegin(), all.rend());
    for (auto& x : all) { u64 k = x.second, m = (1 << 20) - 1, w3 = known[k & m].first, w2 = known[k >> 20 & m].first; store(k >> 40 ? join(join(known[k >> 40].first, w2), w3) : join(w2, w3), x.first); }
    ofstream o(argv[3], ios::binary); o.write("PHR1", 4); o.write((char*)&total, 8); o.write((char*)&slots, 4); o.write((char*)t.data(), size_t(slots) * 4);
    cerr << total << " words read, " << known.size() - 1 << " different, " << pairs << " pairs, " << all.size() - pairs << " threes, the rarest said " << least << " times, " << slots / 262144.0 << " MB, " << clash << " lost\n";
    return o ? 0 : 1;
}
