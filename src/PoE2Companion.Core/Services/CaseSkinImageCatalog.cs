namespace PoE2Companion.Core.Services;

public static class CaseSkinImageCatalog
{
    private static readonly Dictionary<string, string> SkinUrls = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USP-S | Overgrowth"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkjYbf7itX6vytbbZSKOmsHW6VxutJsvNoWSaMmRQguynLytyqdy2eaVUgAsB0QeIIsxfuldy2MO3gtFSI2ooRzSiq3HxA7SlvtfFCD_RGjmYWyQ",
        ["MAG-7 | Heat"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8n5G3wiFO0P-vb_NSMvWXBmiE_uJ_t-l9AX7nzBsk623dm46odHmUbFd1Dcd2RbINtBXtkNDjMbzj5AGKjt4UyijgznQe8JftFTE",
        ["FAMAS | Djinn"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL3n5vh7h1a_s2oaalsM8-ZB2me_uJ_t-l9AXzhwxt-5TiAzdmgd3yeaQ50DZRxEe5b4BXrm4HkPr7kslfcg9pCznjgznQepOOy8CM",
        ["AWP | Graphite"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_C9k7OC7ZbRhJc-RHGaGztF6ueZhW2e2k0l2sW_WzN7_cS6SbgV1CsF3TOEI4EOwloGzNLzg5g3fiIpHxC78kGoXuTqeOjwH",
        ["M4A1-S | Knight"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8ypexwjFS4_ega6F_H_GeMWqV1e96o95lRi67gVNwsWTQzdn4JHyQZ1QhWMZyQe5YsxK-ktPnZOiwtVDcjo9ExS393ytB8G81tGXpYjdX",
        ["CZ75-Auto | Chalice"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLyhMG1_B1a4s28Z71sLM-fB2CY1aBzsrQ5HnyyzBh25jzcyI3_dyqXaFcmC8ByReBZuxi-lYXlMei05FSPlcsbmsOlfuvI",
        ["AK-47 | Elite Build"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwlcK3wiFO0POlPPNSLfGAGmKC2NF6ueZhW2e2wh9y5GjTztirdSqfP1dyCpclR7FZ5xe9wNbhZei25FGPjokXxC2vkGoXuQLr5jvs",
        ["Tec-9 | Slag"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLlm5W5wjZe7KuRYrFjK-mSHGOvxOBxue9sSju6mxoYvzSCkpu3eHPFZwMkWZBzR-cDsEbpm9DvY-yx51fajd8WyXn4hntBvX465OkBVL1lpPMDDuBGag",
        ["AK-47 | Inheritance"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwlcK3wiNQ0OKheqdoLPGaAFicyOl-pK8xGH_nwUt1sGrSz9ivcHKQOAcjXMYkRu5Yuxe4lYCyZOq25VSM2oMT02yg2UxBSEgA",
        ["★ M9 Bayonet | Doppler"] = "https://community.akamai.steamstatic.com/economy/image/-9a81dlWLwJ2UUGcVs_nsVtzdOEdtWwKGZZLQHTxDZ7I56KU0Zwwo4NUX4oFJZEHLbXH5ApeO4YmlhxYQknCRvCo04DEVlxkKgpovbSsLQJf3qr3czxb49KzgL-Kmsj2P7rSnXtU6dd9teTA5475jV2urhcDPzCkfMKLcAE-aV3R-lO5l-e61sfqvZ2fyiBgvikqsXiMyRGw1U1Ja-dm06adSULeWfJvEZCxug",
        ["MP7 | Armor Core"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8jsHf_DNk4uL5V7FhNOKSA2iUxPx4j-1gSCGn2xhw6zjSzYysICiUOgV0Cpd1TORe5BW9w922Nrux5gKLitpGz3irhnlXrnE866qixJk",
        ["Nova | Dark Sigil"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL_kYDhwixU-fORbLZsK_uSHFicyOl-pK8xG3q1lk0l4m2HmI6odXiRbwF1CJchQbEI4RK8kNPiMb-24A3W3YoX02yg2YjfpjSA",
        ["★ Bayonet | Doppler"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLzn4_v8ydP0POjV6ZhIfOYHmKR0-JJveB7TSW2nAcitwKJk4jxNWWVZ1AmDJIlQuZcu0btx9e0Y-205gOL3dhGzS333CpBvHxi6ucEBfcg5OSJ2MqXuBCE",
        ["MP9 | Dark Age"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8js_f_C9k4ve6aahSKf6fD36vzedxuPUnG3uwxxkk6jnWmdqsJy-UbFV0DZV4FLRctUXqwIWyNb_r5Qbdg4lGzzK-0H2q-xqNvQ",
        ["SG 553 | Wave Spray"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLimcO1qx1I_829eLZsOc-ED3GV0tF0ouB_QBa_nBovp3PcwoqtdC3BOwQkCZB3QOIIsxm_kNyyZuzg7w3f2YNEnn6qjS0Y6Clq_a9cBmkkHSs4",
        ["G3SG1 | Demeter"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL2zYXnrB1T9s2sZLFoMP-fF2Cfz9F0ouB_QBa_nBovp3OEnoz4cHnFZgMnD5R5TeQP40Swx4XgNLm34g3ei49FxC2qiXgbuy9t_a9cBh-mV6Cr",
        ["Sawed-Off | Analog Input"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLin4Hl-S1d6c29abNoJP-VCFiXwONzot5lRi67gVN3tWTdyNipdCiQPwdxCJV2RuBY4xa_wILgMLu37leK3otMzHmo3H5J8G81tFoL-ETi",
        ["★ Kukri Knife | Slaughter"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q-vm8YZtsLc-JC2WCwNF6ueZhW2fmwkwj62TWmdyuc3nEOFB1Csd5ReFZtUTpxtXvYb_k4waPj4wXxXitkGoXuVwivb-T",
        ["Desert Eagle | Bronze Deco"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL1m5fn8Sdk7v-RarZiLuqWMXSAwPx9vORWQyC0nQlp4zzdydqtJXuTOgZzW5F4QbNZ4UK7l9e1N-Pq5AeNj9hHmH783S9J6zErvbgcMfnnyA",
        ["AWP | Chrome Cannon"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_DVL0OarZbRoMvWXMWuZxuZi_uM6SXngxR5-smTXw4ugIi6RbVcpXsN1ELUDtxPrktOyNL7h4g2P2tpbjXKpKIbjbD4",
        ["★ Karambit | Case Hardened"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q7uCvZaZkNM-SH1ifyOJztN5iQSC1kCIrujqNjsH7eS2XbwEgXJN3F-YCsBW8m9a1Zbnn5QXZgosXnC_73yxI7is46roHT-N7rZhD0t9F",
        ["MAG-7 | Silver"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8n5G3wiNV0OGnZLJoMs-fB2CY1aAm5Lc7SSyxl0t1sj7Wn9ipdXuRZwMkD5NzRbVftkPsx9LvZOjjsgyMlcsbmlF3IVC_",
        ["★ Kukri Knife | Crimson Web"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q-vm8YZtlOc-EC2WD_uV4uedscCW6khUz_T_VntireXuTa1JxX5EkTbUN4xTqxtXmMuLkslCMjYhNmCyv3yJA6Cd1o7FVHvyqF5M",
        ["Desert Eagle | Hand Cannon"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL1m5fn8Sdk7uORYKVjJPOSAGmfz9F6ueZhW2eww0t-6mrUn977cinDZ1IgD8YiTeUIthjpk9zkYem04wTXj4oRnCv7kGoXuTIzWSlA",
        ["Five-SeveN | Hybrid"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL3l4Dl7idN6vyRbq17JeOWGGKe_uZvsvNgSxa_nBovp3OBmd6oJXyeaQ9yCsZxEOICsUO7kdK0Y-qxtFCN2YsQnCv7i39N7ixp_a9cBsh2vVQD",
        ["CZ75-Auto | Pole Position"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLyhMG1_B1Y-s2tcvM4H-CBC2SZ0ud5vt5lRi67gVNy4mTdzdmgc33COg90DcB2FuMPtxLpldSxZeLn4w2K34NCzXj9hnsY8G81tCL36RK-",
        ["AWP | Worm God"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_DNk7uW-V7B6Kf6WMWuZxuZi_uRoGH3iw0wh4j7cnt6ucSqSZwUkCMB5TLIPsES_kNbuYeOwtgXai4NbjXKpZ4kj0o0",
        ["MAC-10 | Neon Rider"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8n5WxrR1Y-s2jaac8cM-dC2ie0-dytfNWQyC0nQlp5DzTntmgdC7COABxX5NxQrUOtUS5w4LgMu6zsVCK2IJCmyisjitM6DErvbicsEA0SQ",
        ["Galil AR | Shattered"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL2n5rp8SNJ0Pq3V6d_Nf2DAmKvw_x3pu5WQyC0nQlpsm7dn96tcniROgMoX8RzFuIJtRPqxtXhMujjsgLYjIlEzS-ojiIa5jErvbio8HB-SQ",
        ["Nova | Tempest"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL_kYDhwipC0OGrabdkJPWsDHWR1-FJvOhuRz39xUUk4jiHyt_9cXzGZwV2CJJyQbYN4Ua9wdPiZr6x4FTcjIhMzXmsjjQJsHjYOlWGdQ",
        ["AK-47 | Fire Serpent"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwlcK3wiFO0PSneqF-JeKDC2mE_u995LZWTTuygxIYvzSCkpu3cnvFPQB2DpUkROFY4Rntw93lP7i241DbiI1BxSuviHlKunk_6-sHU71lpPMTRLyP4Q",
        ["UMP-45 | Bone Pile"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkk4a0qB1I_829Y7FhLM-XB2aX0-97j-N7Tj-8qhEutDWR1I6rcX3GblRyD5V1TecIsxPukdbuYeqz4Q3ZjopMyiyrjHgfuCdqt-kcEf1yvOcVYJ0",
        ["★ M9 Bayonet | Crimson Web"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Wts2sab1iLvWHMW-J_vlzsvJWRCe6kxgYvzSCkpu3cymVOwYnXJVxE-Rb4xa6kYLiYr-z5AfZjYxEnnn-hi0a6y1p674GUL1lpPONdOoa4g",
        ["SSG 08 | Dezastre"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLijZGwpR1I_PX-MJtpJeqSHXOCxNF6ueZhW2exwEp2tmmEw9epdCjCalQhX5ImQOZbtRixxNTgN-u24AHb2okTmX2vkGoXuacR7BX3",
        ["★ Kukri Knife | Fade"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q-vm8YZtsIc-VD2OV_uJ_t-l9AXyyzEohsGvVn4moIi-VO1N2CJR1E-UD4BXtkIXhMe2x7lbej4tEnyzgznQeN9c5PgA",
        ["AWP | Dragon Lore"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_jdk4veqYaF7IfysCnWRxuF4j-B-Xxa_nBovp3Pdwtj9cC_GaAd0DZdwQu9fuhS4kNy0NePntVTbjYpCyyT_3CgY5i9j_a9cBkcCWUKV",
        ["USP-S | Royal Blue"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkjYbf7itX6vytbbZSKOmsB2mUyOl5j_R6Xxa_nBovp3OAzNv6d3yVbVBxAsNzReNZuxK8kIHnNurj4wTaiNlBnH6q3CMYv3po_a9cBsy26Gzj",
        ["MAC-10 | Indigo"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8n5WxrR1I4M2nZqBkJ_-sD2mU_ulktfhWQyC0nQlptT_VztavJXyfa1QgW5J0FuMCtBLtw4ayMe_g5VPZg49MzCX423sf6TErvbjb2X3Wdg",
        ["MAC-10 | Light Box"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8n5WxrR1W7vH_OJtkLPyGHW6fz9F6ueZhW2e2lBsk4WvXw974diiSblV1DMBxRrEJu0PrwNy1Mruw4gKK3d0TynmskGoXuUBgCcQQ",
        ["Dual Berettas | Hideout"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL0kp_0-B1f-vOiV6ZoMvWHGmaD_uJzpOloQxa0hxQpjDGMnYftb3-WbQ92WcZ4EeFZs0TtxIfvZr_m7wXW2I0TySv93ywd5yxu5-0FAPE7uvqA-FxXgtE",
        ["M4A1-S | Black Lotus"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8ypexwjFS4_ega6F_H_3HDzaD_ux6seJicCW8gQg0jDGMnYftb3-eOgEpDcFyQuMMtRG8kIbhMuK051ba2IMQyH6r3yof5ilv4bwLWfU7uvqA7qRNHGA",
        ["M4A4 | Zirka"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8ypexwjFL0OG6abZSIuKSGGivzedxuPUnSXnqkBwj62vTn9b8cyjBOlNxD8Z2Te8L5Ea8xtbkNe6z7lTajotCmDK-0H35HfkCFQ",
        ["Sawed-Off | Origami"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLin4Hl-S1d6c2tfZt-IeeWCmiWx9F5ouhuTiS6qhEutDWR1IutIyqSalBzWZQjQbUD4UaxltCzNuLgslTejYwTxSn2jCIc5n1jtbscEf1yxjZ09aw",
        ["Galil AR | Eco"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL2n5rp8SNJ0PG7V6NsLPmfMWKTztF6ueZhW2exwExw4WrcyImrcHmTbQAlWcQkQudYt0O5lNfgP-nh5AOL3otAziz7kGoXua-HTb4P",
        ["★ Karambit | Doppler"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q7uCvZaZkNM-SA1iSze91u_FsTju_qhAmoT-Jn4bjJC_4Ml93UtZuRLQPsBawkNfiMbnl5AKMiopCnin7iCJBv31j4rkBBKEg-6zUjV3GY6p9v8dpLWT3Fg",
        ["XM1014 | Irezumi"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLpk8ewrHZk9___OPU5H_mBC32FzOdJvOhuRz39k0h14juBztapc3-fPVIjWZomFucMtxe9m9zmNOjltQ2N2dgTnCr_3zQJsHjkNdtnHQ",
        ["M4A4 | Etch Lord"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8ypexwi8P7qaRe6psK_WRB3OV_uJ_t-l9AXjnw0Qh5GqGn9b_dH3Cbg4nCcAhRLIM4BW7mtXmM7jjtAXai40WmHngznQeK6EUrpc",
        ["Zeus x27 | Olympus"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLln4Xl7x1B6ue9V7BlNf6XC3WvxuFyj-1gSCGn2xl2sm7XnI6hdC-XPAcmXsF2RLIP4xbslty2NLvqswePjYlEySn33S9XrnE8cYTqlUY",
        ["M4A1-S | Bright Water"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8ypexwjFS4_ega6F_H_iKMWiTxO94j-N7Tj-8qhEutDWR1N2scy2Sa1UkC8NyRbMPuhexx4fgYrziswHf395Az3-qiStK5i864-kcEf1ycufvRr8",
        ["P2000 | Chainmail"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL5lYayrXIL0POjV6dlIfmdA2aZzdF6ueZhW2fqxU4k6znTn434JHnEPA9yWcR2TLIJ4UK4w9e2Nbjr4QbX2owXnyr7kGoXuSuECNR4",
        ["★ Karambit | Marble Fade"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q7uCvZaZkNM-SA1idwPx0vORWSSi3kCIrujqNjsGveH2RaVRxX5ohEe4Juhawm4fiM-ji4APf2YMXmSz_hyoduytv4uhWT-N7rfLHGBJ4",
        ["Five-SeveN | Monkey Business"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL3l4Dl7idN6vyRa7FSJvmFC3SV1-t4j-NoQSi9lCIrujqNjsGheXmXPQcoWMFzEO5ZtUOwkILjY7yzsg3ci91DySiohn4buCht4eYET-N7rZVO80Su",
        ["★ Kukri Knife"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGJKz2lu_XuWbwcuyMESA4Fdl-4nnpU7iQA3-kKnr8ytd6s2lfa9_Kb6VXmPGwuogsbNvSyi3zR4jsTnQztyqdS6QP1IoXpoiEeAC5Be5l9CxKaq8sIvgdE5J",
        ["★ M9 Bayonet | Tiger Tooth"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Wts2sab1iLvWHMWae_vp_t-R7cCahlBMgtgKJk4jxNWWTa1QhDMMmQOMJ5BPtkYHuM-KwsVTYjIoQy3n-iStL7yxj57wDB_cs5OSJ2H8uCzPz",
        ["Dual Berettas | Black Limba"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL0kp_0-B1Y-s29baV-L_6sC2uZ1etlj-N7Tj-8qhEutDWR1NyuJC6SPQQoC8N1TLYMthC_kNTmMOKw4gLe2osWmC6vhylB6C5i4OscEf1yNRLqhkE",
        ["Negev | Man-o'-war"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL_m5Hl6x1a4s2gbaNoNs-UAmiC2NF6ueZhW2fikBh352vQyt-sI3mRbQ8lDJpxTLVfuxC5k4W0MLvm5VfeithHnij5kGoXuSdORNFb",
        ["★ Karambit | Fade"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q7uCvZaZkNM-SD1iWwOpzj-1gSCGn20tztm_UyIn_JHKUbgYlWMcmQ-ZcskSwldS0MOnntAfd3YlMzH35jntXrnE8SOGRGG8",
        ["★ Kukri Knife | Case Hardened"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q-vm8YZtsMc-cB2uVxdF9vuhvSha_nBovp3PXwt2pcH_EOgcmWMFzTbMC4RLqlYC1M-qx7g2LjY1HzCX9hysc7n1u_a9cBurVClDy",
        ["UMP-45 | Grand Prix"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkk4a0qB1a4s27ZbRSMvGQC3WvzOtyufRkASjjxU1x42nVyo2rdnKQbA9xX5ohRrYMtBntmtW1N7zj5lDZgthFzC3gznQezoUeLLY",
        ["P250 | Valence"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLhzMOwwiNK0OL8PfRSI_-dGmiF09F6ueZhW2fiwUx14zmDnNagcC-WagUkApslQuBYsUW_ktexPry3swPfiogTyyiqkGoXuQius2mt",
        ["Glock-18 | Block-18"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL2kpnj9h1c4_2tY5tvMvmQBVidzuByouhoQRa_nBovp3PXzov9cyjDbwckXMMkF7IIthOwwNDmY-rq4AzfjItMyH_9iC0YuC04_a9cBk5_kH3q",
        ["USP-S | Jawbreaker"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkjYbf7itX6vytbbZSNeODHViUzulxqd5lRi67gVMl62nUyd2scnOVPAcgA5J2TOFY5xLrlN22YbzgsQaI2IlHyiWojnwa8G81tErOD-_J",
        ["MAC-10 | Graven"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8n5WxrR1a_s2rfKdlJfSsA2aTkL5JsvNoWSaMmRQguynLztytdHieOA92W8N5Re4D4ELtk9O2Nbnq5FfWjIkRn333hn9O731j4_FCD_RXlm8jng",
        ["P2000 | Ocean Foam"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL5lYayrXIL0POjV6t-M_mVF1iSzftzj_E7H3njqh81siuKpYPwJiPTcA91W5N0EOMNskGwkt3gP-vh41GNiNpDn3r83ShL6itj4bsKA6Im-_XJz1aWVAZrXOc",
        ["M4A1-S | Hyper Beast"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8ypexwjFS4_ega6F_H_OGMWrEwL9JuPh5SjuMlxgmoCm6lob-KT-JbwF1WZEjR-YJskK9k9XiYePltAeNjYlAxSn5j34dvCZstb4LB6Ut-7qX0V8Xkv5_2A",
        ["UMP-45 | Motorized"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkk4a0qB1O4uL6PZtsM-OWA2WcxOpJte9uRie2qhEutDWR1N2gcy7DalAhCMd3QucO5EPukN2yN-iw5QyN2IkRzSr6iXtO6StrsL0cEf1y62CUsqE",
        ["★ Bayonet | Slaughter"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLzn4_v8ydP0POjV75oIuKSMWuZxuZi_uU7HyjhwUh-tm_Xydmuc3nGbwN2ApAmQeNfsUXtktOzYuLm5FPajN9bjXKpLQ8HVlE",
        ["Desert Eagle | Golden Koi"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL1m5fn8Sdk7v-Re6dsLPWAMWWCwPh5j-1gSCGn20om6jyGw9qgJHmQaAcgC8MmR7IMthm5m4W2M7zj7wOIj4pGn32o23hXrnE8VHBG1O4",
        ["P90 | Emerald Dragon"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLhx8bf_jdk6-Cvb6tjH-DKXliS0-9gv95lRi67gVMm4m3Vzdmqci-SO1clX8Z1QeYO5xi5mtTuPu7l4FDc2o4TmH32jC1P8G81tLxM49od",
        ["MP7 | Just Smile"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8jsHf8DIM0Pi7e7BSM_2aAmKvzedxuPUnHXrkzU4i4z-Dno6sci3BaQApDpN4R-cCthnqx4W2MunhtgCI3d0QmzK-0H0MYFOvtA",
        ["★ Butterfly Knife | Case Hardened"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Z-ua6bbZrLOmsD3avzud6teVWRCe6kxgYvzSCkpu3ci3BbAZ1CJclFOcKuxTqkIC1Mujm5QbX341Emyyqj3gd730-t-oHUb1lpPNH4e9ugg",
        ["Desert Eagle | Conspiracy"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL1m5fn8Sdk7OeRbKFsJ_yWMWaF0-tjo95lRi67gVMk4WTSm9moI3-QPVBxDJByQOJe40O6k4fnM-zgsQXci4gUyH3_3CMa8G81tJHuULJI",
        ["★ Butterfly Knife"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGJKz2lu_XuWbwcuyMESA4Fdl-4nnpU7iQA3-kKnr8ytd6s2sfbB5JeKVAn7elO8l6LRoF3_hzBsmtWSDzt-rcy3BP1AnXsR4FOJZskG6xtDkM7627xue1dy94mNpNQ",
        ["M4A1-S | Cyrex"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8ypexwjFS4_ega6F_H_OGMWrEwL9lj-JwXSyrqhEutDWR1N77cimSbQQgC8F5QLYCsELpltTnZuvk7wbcjdhDzy_43yMb6ilvt7kcEf1yDWu2yf8",
        ["Negev | Desert-Strike"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL_m5Hl6x1Y-s2gbaNoNs-HB3ORz_1iv_NkcCW6khUz_WnUz42tI3-WOw5zDpAmQOQD4ELskoDlMeni4gTWjoNNmSj_33kcvC51o7FVXp6G1h4",
        ["MP7 | Urban Hazard"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL8jsHf_jdk4uL5JadiLf2SAGOV09F6ueZhW2fgx0gl4WTczdj7I3LFaQYjDcQiE-Beuhe6xIXnP-_l41eKi9pEyH79kGoXuW6iY_I1",
        ["UMP-45 | Labyrinth"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkk4a0qB1T9s2iYapoM8-cHGaexutJvOhuRz39wRtx4WXczNupdS2XawApD5okQLEK5hm4kYHvYrjm5FDbj4MWnnn4ijQJsHh9pjg_2g",
        ["P90 | Asiimov"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLhx8bf_jdk_6v-JaV-KfmeAXGvzedxuPUnTSjikRgksjuBzoz4dXLFb1QoC8QlTLQD4EPqk4LvN-Pns1aMioNBzTK-0H3gQVv65g",
        ["Nova | Koi"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL_kYDhwiFO0PyhfqVSK_-aMWuZxuZi_rBqGCu3xEoksm_SzomhcHiQP1QjD8BxQuAN50TtlIK1Yri05lDeiY5bjXKpu6W3YF0",
        ["★ Butterfly Knife | Slaughter"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Z-ua6bbZrLOmsD2qv2-t0ouBWQyC0nQlp4G_dmdauIC_DPQBzDpclRLINsEXsx92yP7jq7gXd2t1NzCT3iCwc6TErvbhfNpboFw",
        ["★ Butterfly Knife | Fade"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Z-ua6bbZrLOmsD2avx-9ytd5lRi67gVNwsDvSwtqqc3iXZg4kCZYjReYLtRbum9XgYuvm5wbWjtgUzCn3iSsf8G81tFEeH9rw",
        ["P250 | Supernova"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLhzMOwwiFO0PCnfLBoMuOEC2KE_uJ_t-l9AXzlwk5zsGnWz46uICjCPAZ2CZF0QO8LtBjtkNaxZrji7wbY2tkUySXgznQe4Iqu8Lg",
        ["CZ75-Auto | Tigris"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLyhMG1_B1Y-s2tP_FsbeSaCWKC_uJ_t-l9ASvil0R15WjUmYmqc33CaQ91W5QlRbVetETtwNC1P-u34g2L2dpEmS_gznQebcVQ6rs",
        ["★ Butterfly Knife | Crimson Web"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Z-ua6bbZrLOmsBn6v1ut0o95iQSC1kCIrujqNjsH_eHLBbAIpDccmFrIO5xC7l9zgMuux5leNi9lCxH392y5A6yc4sesLT-N7rcbhEmYJ",
        ["SSG 08 | Abyss"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLijZGwpR1a_s2ibbJkIeSbD2mvzedxuPUnH3_jzE1y4TvQyIr9JyieZlckCsRxF-8K50bsxN3gZOzktAzc2IJEzDK-0H1XlSI8xg",
        ["Five-SeveN | Fowl Play"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL3l4Dl7idN6vyRabVSdaesCGKR1eZzovJWQyC0nQlptm_Vw9ercnOUaA8lA5skFuIPsxPqmtXkNu205lfYiN8XnCyvj3hNvDErvbiIo1idJQ",
        ["P2000 | Ivory"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL5lYayrXIL0PG7V7Q_cKDDMW6Gzvxvj-1gSCGn20gism3dz96pc3KVOgYoCpR4TOFZsxbsxNzlYejl7lPWiIJBmX6t235XrnE8r5B4jsA",
        ["Glock-18 | Water Elemental"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL2kpnj9h1Y-s2pZKtuK72fB3aFxP11te99cCW6khUz_TjVyompc3-QOFR2DJQkFOMJtBbqk9LlY-7n5QLZjtkTxCWqhixPv311o7FVIf8eASQ",
        ["PP-Bizon | Osiris"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLzl4zv8x1Y-s2sYb5iLr2cHW6CyP1JvOhuRz39xUxx6jiBz42rIHjBbAcnWZcjROcJsxjtmoXmNe_k5QHajtlNyC2r3zQJsHh050JUDA",
        ["★ Karambit | Doppler (Sapphire)"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Q7uCvZaZkNM-SA1iDwP5muOh7Sha-lA8lvziMgIr9HifOOV5kFMRxFuEM5hi_xNXhMbmx5VCMjd9MyCv6jigc6n064ucLAvZ3_6bViV3fcepqpLtspE0",
        ["★ M9 Bayonet | Doppler (Ruby)"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL6kJ_m-B1Wts2sab1iLvWHMWad_vxjsvhWQiihlxEiuieAnrD1KCzPKhhyX5sjE7MLtRnuxNbjYb-x7gDWiYMTmCms2HlI7H065bsCUPF0-afUkUifZqukeTAH",
        ["★ Bayonet | Doppler (Phase 2)"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLzn4_v8ydP0POjV6BiMOCfC3Wv0eZ3o-Q7cCW6khUz_TjRnNesInvCZ1chXsZ0FLZfsEKxltOyZOzitQLdj40WnCSq3SpO5yt1o7FVDNJZV5E",
        ["★ Reliquary | Mirror of Kalandra (Foil)"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lEdXBsaWNhdGUiLCJzY2FsZSI6MSwicmVhbG0iOiJwb2UyIn1d/26bc31680e/CurrencyDuplicate.png",
        ["★ Reliquary | Mageblood (Foil)"] = "pack://application:,,,/Assets/CaseItems/Mageblood.png",
        ["★ Reliquary | Original Sin (Foil)"] = "pack://application:,,,/Assets/CaseItems/OriginalSin.png",
        ["★ Reliquary | Temporalis Silk Robe (Foil)"] = "pack://application:,,,/Assets/CaseItems/Temporalis.png",
        ["★ Reliquary | Astramentis Stellar Amulet"] = "pack://application:,,,/Assets/CaseItems/Astramentis.png",
        ["★ Reliquary | Dream Fragments Sapphire Ring"] = "pack://application:,,,/Assets/CaseItems/DreamFragments.png",
        ["★ Reliquary | Morior Invictus Grand Regalia"] = "pack://application:,,,/Assets/CaseItems/MoriorInvictus.png",
        ["Unique Gloves | Hand of Wisdom and Action"] = "pack://application:,,,/Assets/CaseItems/HandOfWisdomAndAction.png",
        ["Unique Flask | Olroth's Resolve"] = "pack://application:,,,/Assets/CaseItems/OlrothsResolve.png",
        ["Unique Jewel | Controlled Metamorphosis"] = "pack://application:,,,/Assets/CaseItems/ControlledMetamorphosis.png",
        ["Unique Flask | Melting Maelstrom"] = "pack://application:,,,/Assets/CaseItems/MeltingMaelstrom.png",
        ["Unique Jewel | Heroic Tragedy"] = "pack://application:,,,/Assets/CaseItems/HeroicTragedy.png",
        ["Currency | Perfect Jeweller's Orb"] = "pack://application:,,,/Assets/CaseItems/PerfectJewellersOrb.png",
        ["Currency | Omen of Sinistral Erasure"] = "pack://application:,,,/Assets/CaseItems/OmenOfSinistralErasure.png",
        ["Currency | Omen of Dextral Annulment"] = "pack://application:,,,/Assets/CaseItems/OmenOfDextralAnnulment.png",
        ["Unique Belt | Headhunter"] = "pack://application:,,,/Assets/CaseItems/Headhunter.png",
        ["Unique Ring | Kalandra's Touch"] = "pack://application:,,,/Assets/CaseItems/KalandrasTouch.png",
        ["Unique Flask | Progenesis"] = "pack://application:,,,/Assets/CaseItems/Progenesis.png",
        ["Unique Belt | Ingenuity (80% Roll)"] = "pack://application:,,,/Assets/CaseItems/Ingenuity.png",
        ["Unique Ring | Nimis"] = "pack://application:,,,/Assets/CaseItems/Nimis.png",
        ["Unique Shield | The Squire"] = "pack://application:,,,/Assets/CaseItems/TheSquire.png",
        ["Unique Jewel | Against the Darkness (Extra Lightning)"] = "pack://application:,,,/Assets/CaseItems/AgainstTheDarkness.png",
        ["Currency | Hinekora's Lock"] = "pack://application:,,,/Assets/CaseItems/HinekorasLock.png",
        ["Currency | Mirror Shard"] = "pack://application:,,,/Assets/CaseItems/MirrorShard.png",
        ["Currency | Fracturing Orb"] = "pack://application:,,,/Assets/CaseItems/FracturingOrb.png",
        ["Currency | Sacred Orb"] = "pack://application:,,,/Assets/CaseItems/SacredOrb.png",
        ["Currency | Awakener's Orb"] = "pack://application:,,,/Assets/CaseItems/AwakenersOrb.png",
        ["Currency | Perfect Exalted Orb"] = "pack://application:,,,/Assets/CaseItems/PerfectExaltedOrb.png",
        ["Currency | Divine Orb"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lNb2RWYWx1ZXMiLCJzY2FsZSI6MSwicmVhbG0iOiJwb2UyIn1d/2986e220b3/CurrencyModValues.png",
        ["Currency | Omen of Whittling"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvT21lbnMvVm9vZG9vT21lbnMxRGFyayIsInNjYWxlIjoxLCJyZWFsbSI6InBvZTIifV0/2dea0999d5/VoodooOmens1Dark.png",
        ["Currency | Exalted Orb"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lBZGRNb2RUb1JhcmUiLCJzY2FsZSI6MSwicmVhbG0iOiJwb2UyIn1d/ad7c366789/CurrencyAddModToRare.png",
        ["Currency | Chaos Orb"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lSZXJvbGxSYXJlIiwic2NhbGUiOjEsInJlYWxtIjoicG9lMiJ9XQ/c0ca392a78/CurrencyRerollRare.png",
        ["Currency | Vaal Orb"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lWYWFsIiwic2NhbGUiOjEsInJlYWxtIjoicG9lMiJ9XQ/72bc84396c/CurrencyVaal.png",
        ["Currency | Orb of Annulment"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQW5udWxsT3JiIiwic2NhbGUiOjEsInJlYWxtIjoicG9lMiJ9XQ/2daba8ccca/AnnullOrb.png",
        ["Currency | Regal Orb"] = "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lVcGdyYWRlTWFnaWNUb1JhcmUiLCJzY2FsZSI6MSwicmVhbG0iOiJwb2UyIn1d/e8fb148e80/CurrencyUpgradeMagicToRare.png",

        // Minecraft Free Loot Chest icons
        ["★ Artifact | Nether Star"] = "pack://application:,,,/Assets/CaseItems/Mc_NetherStar.png",
        ["★ Artifact | Netherite Sword (Sharpness V)"] = "pack://application:,,,/Assets/CaseItems/Mc_NetheriteSword.png",
        ["★ Artifact | Totem of Undying"] = "pack://application:,,,/Assets/CaseItems/Mc_Totem.png",
        ["★ Artifact | Elytra Wings"] = "pack://application:,,,/Assets/CaseItems/Mc_Elytra.png",
        ["Rare Gear | Diamond Sword"] = "pack://application:,,,/Assets/CaseItems/Mc_DiamondSword.png",
        ["Rare Gear | Enchanted Golden Apple"] = "pack://application:,,,/Assets/CaseItems/Mc_GoldenApple.png",
        ["Rare Gear | Trident"] = "pack://application:,,,/Assets/CaseItems/Mc_Trident.png",
        ["Treasure | Diamond"] = "pack://application:,,,/Assets/CaseItems/Mc_Diamond.png",
        ["Treasure | Emerald"] = "pack://application:,,,/Assets/CaseItems/Mc_Emerald.png",
        ["Treasure | Ender Pearl"] = "pack://application:,,,/Assets/CaseItems/Mc_EnderPearl.png",
        ["Ore | Gold Ingot"] = "pack://application:,,,/Assets/CaseItems/Mc_GoldIngot.png",
        ["Ore | Iron Ingot"] = "pack://application:,,,/Assets/CaseItems/Mc_IronIngot.png",
        ["Ore | Redstone Dust"] = "pack://application:,,,/Assets/CaseItems/Mc_Redstone.png",
        ["Ore | Lapis Lazuli"] = "pack://application:,,,/Assets/CaseItems/Mc_Lapis.png",
        ["Ore | Coal"] = "pack://application:,,,/Assets/CaseItems/Mc_Coal.png",
        ["Loot | Apple"] = "pack://application:,,,/Assets/CaseItems/Mc_Apple.png",
        ["Loot | Stick"] = "pack://application:,,,/Assets/CaseItems/Mc_Stick.png",
        ["Loot | Feather"] = "pack://application:,,,/Assets/CaseItems/Mc_Feather.png",
        ["Loot | Bone"] = "pack://application:,,,/Assets/CaseItems/Mc_Bone.png",
        ["Loot | Wheat"] = "pack://application:,,,/Assets/CaseItems/Mc_Wheat.png",

        // Exotic Supercars Case photos
        ["★ Hypercar | Bugatti Chiron Super Sport"] = "pack://application:,,,/Assets/CaseItems/Car_BugattiChiron.png",
        ["★ Hypercar | Koenigsegg Jesko Absolut"] = "pack://application:,,,/Assets/CaseItems/Car_KoenigseggJesko.png",
        ["★ Hypercar | Pagani Huayra R"] = "pack://application:,,,/Assets/CaseItems/Car_PaganiHuayra.png",
        ["★ Hypercar | Aston Martin Valkyrie"] = "pack://application:,,,/Assets/CaseItems/Car_AstonMartinValkyrie.png",
        ["Supercar | Ferrari LaFerrari"] = "pack://application:,,,/Assets/CaseItems/Car_FerrariLaFerrari.png",
        ["Supercar | Lamborghini Aventador SVJ"] = "pack://application:,,,/Assets/CaseItems/Car_LamborghiniAventador.png",
        ["Supercar | McLaren P1"] = "pack://application:,,,/Assets/CaseItems/Car_McLarenP1.png",
        ["Luxury | Rolls-Royce Phantom VIII"] = "pack://application:,,,/Assets/CaseItems/Car_RollsRoycePhantom.png",
        ["Track | Porsche 911 GT3 RS"] = "pack://application:,,,/Assets/CaseItems/Car_Porsche911GT3.png",
        ["GT | Mercedes-AMG GT R"] = "pack://application:,,,/Assets/CaseItems/Car_MercedesAMGGT.png",
        ["Sport | Audi R8 V10 Performance"] = "pack://application:,,,/Assets/CaseItems/Car_AudiR8.png",
        ["Sport | Nissan GT-R Nismo"] = "pack://application:,,,/Assets/CaseItems/Car_NissanGTR.png",
        ["Coupe | BMW M4 Competition"] = "pack://application:,,,/Assets/CaseItems/Car_BMWM4.png",
        ["Muscle | Ford Mustang GT"] = "pack://application:,,,/Assets/CaseItems/Car_FordMustang.png",
        ["Roadster | Mazda MX-5 Miata"] = "pack://application:,,,/Assets/CaseItems/Car_MazdaMX5.png",
        ["Daily | Honda Civic Type R"] = "pack://application:,,,/Assets/CaseItems/Car_HondaCivic.png",
    };

    public static string? ResolveImageUrl(string weapon, string skinName)
    {
        var exact = $"{weapon} | {skinName}";
        if (CaseRealAssetCatalog.ExactUrls.TryGetValue(exact, out var realUrl)) return realUrl;
        if (SkinUrls.TryGetValue(exact, out var url)) return url;
        if (skinName.Equals("Vanilla", StringComparison.OrdinalIgnoreCase) && SkinUrls.TryGetValue(weapon, out url)) return url;
        // Strip parenthetical phase/gem suffixes like 'Doppler (Sapphire)' -> 'Doppler'
        int paren = skinName.IndexOf('(');
        if (paren > 0)
        {
            var cleanSkin = skinName[..paren].Trim();
            var cleanKey = $"{weapon} | {cleanSkin}";
            if (SkinUrls.TryGetValue(cleanKey, out url)) return url;
            // Souvenir AWP | Dragon Lore -> AWP | Dragon Lore
            if (weapon.Contains("AWP", StringComparison.OrdinalIgnoreCase) && SkinUrls.TryGetValue($"AWP | {cleanSkin}", out url)) return url;
        }
        if (weapon.Contains("Souvenir AWP", StringComparison.OrdinalIgnoreCase) && SkinUrls.TryGetValue("AWP | Dragon Lore", out url)) return url;

        const string Pack = "pack://application:,,,/Assets/CaseItems/";
        var combined = $"{weapon} {skinName}";

        // 1. Dedicated bespoke icons for all 10 new crates (matched FIRST so they NEVER cross-match CS/PoE/Minecraft!)
        // PC Components Crate (Real Wikimedia Commons GPU / CPU / RAM photos!)
        if (weapon.Contains("GPU", StringComparison.OrdinalIgnoreCase))
            return combined.Contains("5090", StringComparison.OrdinalIgnoreCase) || combined.Contains("5080", StringComparison.OrdinalIgnoreCase) || combined.Contains("4090", StringComparison.OrdinalIgnoreCase)
                ? Pack + "PcReal_Gpu5090.png" : Pack + "PcReal_GpuMid.png";
        if (weapon.Contains("CPU", StringComparison.OrdinalIgnoreCase))
            return combined.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? Pack + "PcReal_CpuIntel.png" : Pack + "PcReal_CpuAmd.png";
        if (weapon.Contains("RAM", StringComparison.OrdinalIgnoreCase))
            return combined.Contains("DDR5", StringComparison.OrdinalIgnoreCase) ? Pack + "PcReal_RamDdr5.png" : Pack + "PcReal_RamDdr4.png";

        // R6 Siege Alpha Pack
        if (weapon.Contains("Black Ice", StringComparison.OrdinalIgnoreCase) || skinName.Contains("Black Ice", StringComparison.OrdinalIgnoreCase))
            return combined.Contains("SMG", StringComparison.OrdinalIgnoreCase) || combined.Contains("MP5", StringComparison.OrdinalIgnoreCase) || combined.Contains("MP7", StringComparison.OrdinalIgnoreCase) || combined.Contains("P90", StringComparison.OrdinalIgnoreCase)
                ? Pack + "R6_BlackIceSmg.png" : Pack + "R6_BlackIceRifle.png";
        if (weapon.Contains("Siege", StringComparison.OrdinalIgnoreCase))
            return Pack + "R6_AlphaPackSkin.png";

        // Fortnite Chapter 1 Supply Drop
        if (weapon.Contains("Ch1", StringComparison.OrdinalIgnoreCase))
        {
            if (combined.Contains("Infinity Blade", StringComparison.OrdinalIgnoreCase)) return Pack + "Fn_InfinityBlade.png";
            if (combined.Contains("Chug Jug", StringComparison.OrdinalIgnoreCase) || combined.Contains("Chug Splash", StringComparison.OrdinalIgnoreCase)) return Pack + "Fn_ChugJug.png";
            if (combined.Contains("Shield", StringComparison.OrdinalIgnoreCase) || combined.Contains("Slurp", StringComparison.OrdinalIgnoreCase)) return Pack + "Fn_ShieldPot.png";
            if (combined.Contains("Boogie", StringComparison.OrdinalIgnoreCase) || combined.Contains("Rift", StringComparison.OrdinalIgnoreCase) || combined.Contains("Impulse", StringComparison.OrdinalIgnoreCase) || combined.Contains("Shockwave", StringComparison.OrdinalIgnoreCase) || combined.Contains("Clinger", StringComparison.OrdinalIgnoreCase)) return Pack + "Fn_BoogieBomb.png";
            if (combined.Contains("Medkit", StringComparison.OrdinalIgnoreCase) || combined.Contains("Bandage", StringComparison.OrdinalIgnoreCase) || combined.Contains("Campfire", StringComparison.OrdinalIgnoreCase) || combined.Contains("Apple", StringComparison.OrdinalIgnoreCase) || combined.Contains("Bush", StringComparison.OrdinalIgnoreCase) || combined.Contains("Port-a", StringComparison.OrdinalIgnoreCase) || combined.Contains("Launch Pad", StringComparison.OrdinalIgnoreCase)) return Pack + "Fn_Medkit.png";
            if (combined.Contains("Pump", StringComparison.OrdinalIgnoreCase) || combined.Contains("Shotgun", StringComparison.OrdinalIgnoreCase)) return Pack + "Fn_Pump.png";
            if (combined.Contains("Sniper", StringComparison.OrdinalIgnoreCase) || combined.Contains("Hunting", StringComparison.OrdinalIgnoreCase) || combined.Contains("Missile", StringComparison.OrdinalIgnoreCase) || combined.Contains("Rocket", StringComparison.OrdinalIgnoreCase)) return Pack + "Fn_Sniper.png";
            return Pack + "Fn_Scar.png";
        }

        // Terraria Moon Lord
        if (weapon.Contains("Terraria", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Moon Lord", StringComparison.OrdinalIgnoreCase))
        {
            if (combined.Contains("Prism", StringComparison.OrdinalIgnoreCase) || combined.Contains("Typhoon", StringComparison.OrdinalIgnoreCase) || combined.Contains("Harmony", StringComparison.OrdinalIgnoreCase) || combined.Contains("Terraprisma", StringComparison.OrdinalIgnoreCase)) return Pack + "Ter_LastPrism.png";
            if (combined.Contains("Eye", StringComparison.OrdinalIgnoreCase) || combined.Contains("Scarf", StringComparison.OrdinalIgnoreCase) || combined.Contains("Shield", StringComparison.OrdinalIgnoreCase) || combined.Contains("Phone", StringComparison.OrdinalIgnoreCase)) return Pack + "Ter_Eye.png";
            if (combined.Contains("Potion", StringComparison.OrdinalIgnoreCase) || combined.Contains("Gel", StringComparison.OrdinalIgnoreCase) || combined.Contains("Torch", StringComparison.OrdinalIgnoreCase) || combined.Contains("Luminite", StringComparison.OrdinalIgnoreCase)) return Pack + "Ter_Potion.png";
            return Pack + "Ter_Zenith.png";
        }

        // Elden Ring Remembrance
        if (weapon.Contains("Remembrance", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Talisman", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Legendary", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Weapon", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Consumable", StringComparison.OrdinalIgnoreCase))
        {
            if (combined.Contains("Katana", StringComparison.OrdinalIgnoreCase) || combined.Contains("Malenia", StringComparison.OrdinalIgnoreCase) || combined.Contains("Rivers", StringComparison.OrdinalIgnoreCase) || combined.Contains("Moonveil", StringComparison.OrdinalIgnoreCase) || combined.Contains("Nagakiba", StringComparison.OrdinalIgnoreCase)) return Pack + "Er_Katana.png";
            if (combined.Contains("Rune", StringComparison.OrdinalIgnoreCase) || combined.Contains("Talisman", StringComparison.OrdinalIgnoreCase) || combined.Contains("Shard", StringComparison.OrdinalIgnoreCase) || combined.Contains("Erdtree", StringComparison.OrdinalIgnoreCase) || combined.Contains("Flask", StringComparison.OrdinalIgnoreCase) || combined.Contains("Stone", StringComparison.OrdinalIgnoreCase) || combined.Contains("Finger", StringComparison.OrdinalIgnoreCase) || combined.Contains("Crab", StringComparison.OrdinalIgnoreCase) || combined.Contains("Rowa", StringComparison.OrdinalIgnoreCase) || combined.Contains("Insignia", StringComparison.OrdinalIgnoreCase) || combined.Contains("Ashes", StringComparison.OrdinalIgnoreCase)) return Pack + "Er_Talisman.png";
            return Pack + "Er_Greatsword.png";
        }

        // Valorant Night Market
        if (weapon.Contains("Melee", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Vandal", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Phantom", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Operator", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Sheriff", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Ghost", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Spectre", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Classic", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Bulldog", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Marshal", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Sidearm", StringComparison.OrdinalIgnoreCase) || weapon.Equals("SMG", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Rifle", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Shotgun", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Buddy", StringComparison.OrdinalIgnoreCase))
        {
            if (weapon.Contains("Melee", StringComparison.OrdinalIgnoreCase)) return Pack + "Val_Melee.png";
            if (weapon.Equals("Buddy", StringComparison.OrdinalIgnoreCase)) return Pack + "Val_Buddy.png";
            return Pack + "Val_Vandal.png";
        }

        // Cosmic Observatory — Planets & Worlds
        if (weapon.Contains("Planet", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Celestial", StringComparison.OrdinalIgnoreCase))
        {
            if (combined.Contains("Sagittarius", StringComparison.OrdinalIgnoreCase) || combined.Contains("Black Hole", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_black_hole.png";
            if (combined.Contains("Kepler", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_kepler.png";
            if (combined.Contains("Saturn", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_saturn.png";
            if (combined.Contains("Jupiter", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_jupiter.png";
            if (combined.Contains("Neptune", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_neptune.png";
            if (combined.Contains("Uranus", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_uranus.png";
            if (combined.Contains("Earth", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_earth.png";
            if (combined.Contains("Mars", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_mars.png";
            if (combined.Contains("Titan", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_titan.png";
            if (combined.Contains("Europa", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_europa.png";
            if (combined.Contains("Venus", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_venus.png";
            if (combined.Contains("Mercury", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_mercury.png";
            if (combined.Contains("Pluto", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_pluto.png";
            if (combined.Contains("Ceres", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_ceres.png";
            if (combined.Contains("Comet", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_comet.png";
            if (combined.Contains("Moon", StringComparison.OrdinalIgnoreCase)) return Pack + "planet_moon.png";
            return Pack + "planet_earth.png";
        }

        // Destiny 2 Exotic Engram Vault
        if (weapon.Contains("Destiny 2", StringComparison.OrdinalIgnoreCase))
        {
            if (combined.Contains("Gjallarhorn", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_gjallarhorn.png";
            if (combined.Contains("Vex Mythoclast", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_vex_mythoclast.png";
            if (combined.Contains("One Thousand Voices", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_one_thousand_voices.png";
            if (combined.Contains("Ace of Spades", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_ace_of_spades.png";
            if (combined.Contains("Thorn", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_thorn.png";
            if (combined.Contains("Last Word", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_the_last_word.png";
            if (combined.Contains("Whisper", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_whisper.png";
            if (combined.Contains("Anarchy", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_anarchy.png";
            if (combined.Contains("Outbreak", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_outbreak.png";
            if (combined.Contains("Sunshot", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_sunshot.png";
            if (combined.Contains("Telesto", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_telesto.png";
            if (combined.Contains("Witherhoard", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_witherhoard.png";
            if (combined.Contains("Osteo Striga", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_osteo_striga.png";
            if (combined.Contains("Divinity", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_divinity.png";
            if (combined.Contains("Trinity Ghoul", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_trinity_ghoul.png";
            if (combined.Contains("Riskrunner", StringComparison.OrdinalIgnoreCase)) return Pack + "destiny2_riskrunner.png";
            return Pack + "destiny2_gjallarhorn.png";
        }

        // OSRS Master Clue Casket
        if (weapon.Contains("3rd Age", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Mega Rare", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Clue Rare", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Gear", StringComparison.OrdinalIgnoreCase) || combined.Contains("Scimitar", StringComparison.OrdinalIgnoreCase) || combined.Contains("Dragon Dagger", StringComparison.OrdinalIgnoreCase) || combined.Contains("Purple Sweets", StringComparison.OrdinalIgnoreCase) || combined.Contains("Nature Runes", StringComparison.OrdinalIgnoreCase) || combined.Contains("Shark", StringComparison.OrdinalIgnoreCase) || combined.Contains("Cabbage", StringComparison.OrdinalIgnoreCase))
        {
            if (combined.Contains("Bow", StringComparison.OrdinalIgnoreCase) || combined.Contains("Crossbow", StringComparison.OrdinalIgnoreCase)) return Pack + "Osrs_Bow.png";
            if (combined.Contains("Shield", StringComparison.OrdinalIgnoreCase) || combined.Contains("Helm", StringComparison.OrdinalIgnoreCase) || combined.Contains("Boots", StringComparison.OrdinalIgnoreCase) || combined.Contains("Amulet", StringComparison.OrdinalIgnoreCase) || combined.Contains("Necklace", StringComparison.OrdinalIgnoreCase) || combined.Contains("Pet", StringComparison.OrdinalIgnoreCase)) return Pack + "Osrs_Shield.png";
            return Pack + "Osrs_3rdAge.png";
        }

        // Pokemon Vintage 1st Ed
        if (weapon.Contains("Card", StringComparison.OrdinalIgnoreCase))
        {
            if (combined.Contains("Charizard", StringComparison.OrdinalIgnoreCase) || combined.Contains("Fire", StringComparison.OrdinalIgnoreCase) || combined.Contains("Charmander", StringComparison.OrdinalIgnoreCase)) return Pack + "Pkmn_Charizard.png";
            if (combined.Contains("Umbreon", StringComparison.OrdinalIgnoreCase) || combined.Contains("Lugia", StringComparison.OrdinalIgnoreCase) || combined.Contains("Mewtwo", StringComparison.OrdinalIgnoreCase) || combined.Contains("Gengar", StringComparison.OrdinalIgnoreCase) || combined.Contains("Giratina", StringComparison.OrdinalIgnoreCase)) return Pack + "Pkmn_Moonbreon.png";
            return Pack + "Pkmn_Card.png";
        }

        // 5-Star Celestial Wish Banner
        if (weapon.Contains("Wish", StringComparison.OrdinalIgnoreCase)) return Pack + "Wish_Star.png";

        // Swiss Horology Vault (Luxury Watches)
        if (weapon.Contains("Watch", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Timepiece", StringComparison.OrdinalIgnoreCase))
            return weapon.Contains("Timepiece", StringComparison.OrdinalIgnoreCase) || combined.Contains("Rainbow", StringComparison.OrdinalIgnoreCase) || combined.Contains("Gold", StringComparison.OrdinalIgnoreCase)
                ? Pack + "Watch_Gold.png" : Pack + "Watch_Steel.png";

        // 2. Smart weapon-prefix match for expanded CS:GO, PoE 2, Minecraft & Exotic Supercars items
        foreach (var kvp in SkinUrls)
        {
            int pipe = kvp.Key.IndexOf(" | ", StringComparison.Ordinal);
            if (pipe > 0 && kvp.Key[..pipe].Equals(weapon, StringComparison.OrdinalIgnoreCase))
                return kvp.Value;
        }

        // Supercar brand fallbacks
        if (combined.Contains("Bugatti", StringComparison.OrdinalIgnoreCase)) return SkinUrls["★ Hypercar | Bugatti Chiron Super Sport"];
        if (combined.Contains("Koenigsegg", StringComparison.OrdinalIgnoreCase)) return SkinUrls["★ Hypercar | Koenigsegg Jesko Absolut"];
        if (combined.Contains("Pagani", StringComparison.OrdinalIgnoreCase)) return SkinUrls["★ Hypercar | Pagani Huayra R"];
        if (combined.Contains("Ferrari", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Supercar | Ferrari LaFerrari"];
        if (combined.Contains("Lamborghini", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Supercar | Lamborghini Aventador SVJ"];
        if (combined.Contains("McLaren", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Supercar | McLaren P1"];
        if (combined.Contains("Porsche", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Track | Porsche 911 GT3 RS"];
        if (combined.Contains("Rolls-Royce", StringComparison.OrdinalIgnoreCase) || combined.Contains("Bentley", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Luxury | Rolls-Royce Phantom VIII"];
        if (combined.Contains("BMW", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Coupe | BMW M4 Competition"];
        if (combined.Contains("Mercedes", StringComparison.OrdinalIgnoreCase)) return SkinUrls["GT | Mercedes-AMG GT R"];
        if (combined.Contains("Nissan", StringComparison.OrdinalIgnoreCase) || combined.Contains("Toyota", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Sport | Nissan GT-R Nismo"];
        if (combined.Contains("Dodge", StringComparison.OrdinalIgnoreCase) || combined.Contains("Chevrolet", StringComparison.OrdinalIgnoreCase) || combined.Contains("Corvette", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Muscle | Ford Mustang GT"];
        if (weapon.Contains("Hypercar", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Supercar", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Daily", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Sport", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Sport | Audi R8 V10 Performance"];

        // Expanded Minecraft & PoE 2 & CS:GO fallbacks
        if (weapon.Contains("Artifact", StringComparison.OrdinalIgnoreCase) || weapon.Equals("Rare Gear", StringComparison.OrdinalIgnoreCase)) return SkinUrls["★ Artifact | Nether Star"];
        if (weapon.Equals("Treasure", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Treasure | Diamond"];
        if (weapon.Equals("Ore", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Ore | Gold Ingot"];
        if (weapon.Equals("Loot", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Loot | Apple"];
        if (weapon.Contains("Unique", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Reliquary", StringComparison.OrdinalIgnoreCase)) return SkinUrls["★ Reliquary | Mirror of Kalandra (Foil)"];
        if (weapon.Equals("Currency", StringComparison.OrdinalIgnoreCase)) return SkinUrls["Currency | Divine Orb"];
        if (weapon.Contains("Knife", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Karambit", StringComparison.OrdinalIgnoreCase) || weapon.Contains("Bayonet", StringComparison.OrdinalIgnoreCase)) return SkinUrls["★ Karambit | Doppler"];

        return SkinUrls["AK-47 | Inheritance"];
    }
}
