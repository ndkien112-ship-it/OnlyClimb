using System.Collections.Generic;
using UnityEngine;

// SOUND BANK: kho âm thanh MP3 trong Resources/Sounds, chia theo nhóm thư mục.
public static class SoundBank
{
    public const string Folder = "Sounds/";

    // Mỗi nhóm: phần tử đầu là tên thư mục, các phần tử sau là tên file trong thư mục đó
    public static readonly string[][] Groups =
    {
        new[] { "01_Player", "player_jump", "player_land", "player_lava_death", "ledge_grab", "ledge_climb" },
        new[] { "02_Pickups", "coin_pickup", "mushroom_pickup", "energy_pickup" },
        new[] { "03_Traps", "saw_buzz", "saw_clang", "blade_whir", "blade_clang", "spinblade_whir", "spinblade_slice",
            "spike_rattle", "spike_shing", "spike_scrape", "spikeblock_hum", "spikeblock_hit", "roller_clang",
            "hammer_whoosh", "hammer_boom", "hammer_tweet", "punch_boing", "punch_smack", "spring_rattle", "spring_boing",
            "pad_boing", "pad_chime", "wind_gust", "oil_squelch", "barrel_rumble", "barrel_thump",
            "guillotine_creak", "guillotine_slam", "guillotine_click", "crossbow_tick", "crossbow_twang", "crossbow_thunk", "FlameWhoosh" },
        new[] { "04_Bomb", "mortar_thoomp", "mortar_thud", "bomb_beep", "bomb_boom" },
        new[] { "05_Monster", "monster_huh", "monster_chomp", "monster_poof" },
        new[] { "06_Key_Door", "key_chime", "door_locked", "door_unlock", "door_creak", "door_flash" },
        new[] { "07_Checkpoint", "cp_thud", "cp_chime", "cp_used" },
        new[] { "08_Celebration", "ascent_riser", "arrival_sting", "victory_fanfare", "fw_whoosh", "fw_boom", "fw_crackle" },
        new[] { "09_Menu_Intro", "menu_hover", "menu_click", "menu_whoosh", "intro_whoosh", "intro_boom" },
        new[] { "10_Music", "bgm_synthwave" },
        new[] { "11_Sky", "jet_rumble", "meteor_roar" },
        new[] { "12_Idle", "idle_puff", "idle_gulp", "idle_beat", "idle_salute", "idle_whistle", "idle_yawn", "idle_magic", "idle_chew" },
        new[] { "13_Rewards", "reward_claim", "quest_complete", "chest_open" },
        new[] { "14_Sea", "ocean_loop", "boat_creak", "seagull", "oar_splash", "hull_crash", "motor_loop", "whirlpool_loop", "mine_blast", "geyser_burst", "geyser_rumble", "leviathan_roar", "leviathan_growl", "leviathan_snarl" }
    };

    static Dictionary<string, string> groupOf;
    // Cache: file đã load một lần thì lần sau lấy ngay, không load lại
    static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

    // Tìm tên file thuộc thư mục nào (dựng Dictionary một lần để tra nhanh)
    public static string GroupOf(string name)
    {
        if (groupOf == null)
        {
            groupOf = new Dictionary<string, string>();
            foreach (string[] g in Groups)
                for (int i = 1; i < g.Length; i++) groupOf[g[i]] = g[0];
        }
        string folder;
        return groupOf.TryGetValue(name, out folder) ? folder : null;
    }

    // Load âm thanh theo tên: tìm trong cache, nếu chưa có thì Resources.Load rồi lưu cache
    public static AudioClip Load(string name)
    {
        AudioClip clip;
        if (cache.TryGetValue(name, out clip)) return clip;
        string group = GroupOf(name);
        if (group != null) clip = Resources.Load<AudioClip>(Folder + group + "/" + name);
        if (clip == null) clip = Resources.Load<AudioClip>(Folder + name);
        // Cắt khoảng lặng
        if (clip != null) clip = Trim(clip, name);
        cache[name] = clip;
        return clip;
    }

    // MP3 thường có đệm im lặng ở đầu/cuối; hàm này đọc mẫu âm (GetData), bỏ phần im lặng, tạo clip mới
    static AudioClip Trim(AudioClip src, string name)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return src;
#endif
        if (src.loadType != AudioClipLoadType.DecompressOnLoad) return src;
        if (src.loadState != AudioDataLoadState.Loaded) src.LoadAudioData();
        int ch = src.channels;
        float[] data = new float[src.samples * ch];
        if (!src.GetData(data, 0)) return src;
        int frames = src.samples;
        int first = 0, last = frames - 1;
        // Dò từ đầu và từ cuối tới mẫu đầu tiên có tiếng
        while (first < frames && Silent(data, first, ch)) first++;
        while (last > first && Silent(data, last, ch)) last--;
        int limit = src.frequency / 10;
        if (first > limit) first = 0;
        if (frames - 1 - last > limit) last = frames - 1;
        if (first == 0 && last == frames - 1) return src;
        int len = last - first + 1;
        float[] cut = new float[len * ch];
        System.Array.Copy(data, first * ch, cut, 0, cut.Length);
        // Tạo clip mới từ phần có tiếng
        AudioClip c = AudioClip.Create(name, len, ch, src.frequency, false);
        c.SetData(cut, 0);
        return c;
    }

    static bool Silent(float[] d, int frame, int ch)
    {
        for (int c = 0; c < ch; c++)
            if (Mathf.Abs(d[frame * ch + c]) > 0.0002f) return false;
        return true;
    }
}
