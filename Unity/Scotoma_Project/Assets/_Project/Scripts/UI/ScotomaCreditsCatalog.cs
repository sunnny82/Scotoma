using System.Text;

namespace Scotoma.UI
{
    /// <summary>
    /// 인게임 크레딧(메인·일시정지·엔딩 롤) 및 법적 라이선스 고지 화면(G6-02)의 단일 출처 카탈로그.
    /// 저장소 루트 THIRD_PARTY_NOTICES.txt와 동일하게 CC BY 4.0, CC BY 3.0, CC0 1.0, 상용 스토어 EULA 및
    /// SIL Open Font License 1.1 전문을 빠짐없이 구조화하여 제공합니다.
    /// </summary>
    public static class ScotomaCreditsCatalog
    {
        public readonly struct CreditEntry
        {
            public readonly string Primary;
            public readonly string Secondary;

            public CreditEntry(string primary, string secondary = null)
            {
                Primary = primary;
                Secondary = secondary;
            }
        }

        public readonly struct CreditSection
        {
            public readonly string IndexTag;
            public readonly string Heading;
            public readonly string Subtitle;
            public readonly CreditEntry[] Entries;
            public readonly string LegalFootnote;

            public CreditSection(string indexTag, string heading, string subtitle, CreditEntry[] entries, string legalFootnote = null)
            {
                IndexTag = indexTag;
                Heading = heading;
                Subtitle = subtitle;
                Entries = entries;
                LegalFootnote = legalFootnote;
            }
        }

        internal const string TeamNames = "김태양 · 노지섭";
        internal const string EndingContributorsLine =
            "lionclaw0612 · Naked Singularity Studio · stfuaahil · Gunnar Correa\n" +
            "HippoStance · Tytan · Mik Santos · lhaegy.fu\n" +
            "Just8 · Dumokan Art · franciscomedina77";

        private static readonly CreditSection[] CatalogSections =
        {
            new CreditSection(
                "01",
                "3D 모델 · CREATIVE COMMONS ATTRIBUTION 4.0",
                "License: https://creativecommons.org/licenses/by/4.0/",
                new[]
                {
                    new CreditEntry(
                        "Microscope  —  lionclaw0612",
                        "https://sketchfab.com/3d-models/microscope-dd9e73d51edb43198bd40d0bbd2dd54e\n변경: 48cm 높이 보정, URP 재질 변환, 1K 텍스처, 흰색 도장"),
                    new CreditEntry(
                        "Laboratory Cabinet Storage | PBR Low poly | FREE  —  Naked Singularity Studio",
                        "https://sketchfab.com/3d-models/laboratory-cabinet-storage-pbr-low-poly-free-6c5d3bde09dd4f55ad973d8429441190\n변경: 1.8m 높이 보정, URP 도장·유리 재질, 1K 텍스처, 단순 충돌체 (NoAI 준수)"),
                    new CreditEntry(
                        "Syringe  —  stfuaahil",
                        "https://sketchfab.com/3d-models/syringe-324b3ed0026940808db353c8c6d7450e\n변경: 18cm 길이 보정, URP 유리·금속 재질, 1K 텍스처"),
                    new CreditEntry(
                        "Hospital Stretcher  —  Gunnar Correa",
                        "https://sketchfab.com/3d-models/hospital-stretcher-a74239ec0dfe454a906c339071855d87\n변경: 2.1m 길이 보정, URP 재질 변환, 1K 텍스처"),
                    new CreditEntry(
                        "Kitchen Sink  —  HippoStance",
                        "https://sketchfab.com/3d-models/kitchen-sink-504248ed68e3480a807aced6f002b2d5\n변경: 폭 1.25m 보정, URP 재질·마스크 패킹, 1K 텍스처"),
                    new CreditEntry(
                        "Desktop Computer  —  Tytan",
                        "https://skfb.ly/6RCNx\n변경: URP 재질 변환, 화면 메시 분리(꺼진 상태), 크기·위치 보정"),
                    new CreditEntry(
                        "Old Filing Cabinet  —  Mik Santos",
                        "https://skfb.ly/o6V8Q\n변경: URP 재질 변환, 텍스처 크기 제한, 크기·방향 보정"),
                    new CreditEntry(
                        "Simple Elevator with Animation  —  lhaegy.fu",
                        "https://skfb.ly/oDAsr\n변경: GLB 부품 추출·프리팹화, URP 재질 변환, 고장 승강기 천장 개구부 가공"),
                    new CreditEntry(
                        "Free modular air duct kit  —  Just8",
                        "https://skfb.ly/ox98F\n변경: Unity 좌표·UV 변환, 직선/곡선 프리팹 분리, URP 재질(2K), 내부 충돌체"),
                    new CreditEntry(
                        "Ladder, Railing and Flood Light Set Up  —  Dumokan Art (DudleyLong)",
                        "https://skfb.ly/6UuUU  ·  https://sketchfab.com/DudleyLong\n변경: 미터 단위 보정, 사다리·케이지 분리, URP 재질(1K)"),
                    new CreditEntry(
                        "Seguro Digital de Acceso - Security Entry Lock  —  franciscomedina77",
                        "https://skfb.ly/oxQsw\n변경: FBX 변환, 높이 34cm 보정, URP 재질 및 황색 표시등 적용"),
                    new CreditEntry(
                        "EC 135  —  GRIP420",
                        "https://skfb.ly/67ZY7\n변경: URP 재질·텍스처 변환, 옥상 착륙장 크기·배치 보정, 로터 회전축 분리")
                }),
            new CreditSection(
                "02",
                "환경 · 소품  ·  CC0 1.0 & STORE EULA",
                "Public Domain & Licensed Asset Packs",
                new[]
                {
                    new CreditEntry(
                        "Poly Haven  (CC0 1.0)",
                        "https://polyhaven.com/license\nMounted Fluorescent Lights, Office Notepads, Stationery Supplies, Modular Fire Escape, Chemistry Set, Medical Box, Metal Office Desk, Worn Metal Rack, School Chair, Vintage Radio Transceiver, Modular Electric Cables, Modular Industrial Pipes 01, Metal Tool Chest, Portable Generator, Power Box 01, Old Military Crate"),
                    new CreditEntry(
                        "ambientCG  (CC0 1.0)",
                        "https://docs.ambientcg.com/license/\nPainted Plaster 017, Metal 032"),
                    new CreditEntry(
                        "Innerscene & tevy  (CC0 1.0)",
                        "Privacy curtain and ceiling track, Patient bedside cabinet, Folded Towel Stack"),
                    new CreditEntry(
                        "RetroStyle Games  (Unity Asset Store EULA / Fab License)",
                        "Gas & Dash FREE, Turnstile Fare Gate, Subway Vending Machine"),
                    new CreditEntry(
                        "Factory props  (Unity Asset Store EULA)",
                        "Electrical shield"),
                    new CreditEntry(
                        "DNK_DEV  (Unity Asset Store EULA, ID 80117)",
                        "PBR - Hospital Horror Pack. Free v1.2")
                }),
            new CreditSection(
                "03",
                "오디오 · 배경음악  ·  AUDIO & MUSIC",
                "Spatial SFX & Original Soundtrack",
                new[]
                {
                    new CreditEntry(
                        "발걸음 효과음 — \"Footsteps on different surfaces\" by congusbongus",
                        "https://opengameart.org/content/footsteps-on-different-surfaces\n" +
                        "콘크리트·타일: swuing (footstep-concrete.wav), ceberation (Squeaky footstep.wav) — CC BY 3.0\n" +
                        "https://freesound.org/people/swuing/sounds/38873/  ·  https://freesound.org/people/ceberation/sounds/235524/\n" +
                        "https://creativecommons.org/licenses/by/3.0/\n" +
                        "철판: Eelke (fboots on aluminum ladder 01) — CC BY 4.0  ·  https://freesound.org/people/Eelke/sounds/462598/\n" +
                        "매트: MindlessTrails (FootstepsCarpet.wav) — CC0 1.0  ·  https://freesound.org/people/MindlessTrails/sounds/509534/\n" +
                        "변경: 개별 소리 선택·분리, 파일명·재생 규칙 변경, 매트 모노 변환·페이드 및 레벨 보정"),
                    new CreditEntry(
                        "배경음악  —  Original Ambient Tracks",
                        "AI 생성 배경음악 3곡 (Takes 01–03)")
                }),
            new CreditSection(
                "04",
                "글꼴  ·  SIL OPEN FONT LICENSE 1.1",
                "Bundled Typography",
                new[]
                {
                    new CreditEntry("Gowun Batang", "Copyright © 2021 The Gowun Project Authors (SIL OFL 1.1)"),
                    new CreditEntry("IBM Plex Sans KR", "Copyright © 2021 IBM Corp. (SIL OFL 1.1)"),
                    new CreditEntry("Noto Sans KR / Scotoma Terminal", "Scotoma Terminal is a subset of Noto Sans KR (SIL OFL 1.1)"),
                    new CreditEntry("Noto Sans SC (CJK JP/ZH UI Font)", "© 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source' (SIL OFL 1.1)")
                },
                "SIL OPEN FONT LICENSE Version 1.1 - 26 February 2007\n\n" +
                "Permission is hereby granted, free of charge, to any person obtaining a copy of the Font Software, " +
                "to use, study, copy, merge, embed, modify, redistribute, and sell modified and unmodified copies of " +
                "the Font Software, subject to the following conditions:\n" +
                "1) Neither the Font Software nor any of its individual components, in Original or Modified Versions, may be sold by itself.\n" +
                "2) Original or Modified Versions of the Font Software may be bundled, redistributed and/or sold with any software, " +
                "provided that each copy contains the above copyright notice and this license.\n" +
                "3) No Modified Version of the Font Software may use the Reserved Font Name(s) unless explicit written permission is granted.\n" +
                "4) The name(s) of the Copyright Holder(s) or the Author(s) shall not be used to promote, endorse or advertise any Modified Version.\n" +
                "5) The Font Software, modified or unmodified, in part or in whole, must be distributed entirely under this license.\n\n" +
                "THE FONT SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND.")
        };

        public static CreditSection[] Sections => CatalogSections;

        public static string BuildFullCreditsText()
        {
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine("SCOTOMA: Blind Angle  —  스코토마: 사각지대");
            sb.AppendLine("3D 1인칭 시선 역학 심리 공포");
            sb.Append("제작 / Developed by ").AppendLine(TeamNames);
            sb.AppendLine();

            for (int s = 0; s < CatalogSections.Length; s++)
            {
                CreditSection section = CatalogSections[s];
                sb.Append(section.IndexTag).Append("  ").AppendLine(section.Heading);
                if (!string.IsNullOrEmpty(section.Subtitle))
                {
                    sb.AppendLine(section.Subtitle);
                }
                sb.AppendLine();

                for (int i = 0; i < section.Entries.Length; i++)
                {
                    CreditEntry entry = section.Entries[i];
                    sb.Append("· ").AppendLine(entry.Primary);
                    if (!string.IsNullOrEmpty(entry.Secondary))
                    {
                        sb.AppendLine(entry.Secondary);
                    }
                    sb.AppendLine();
                }

                if (!string.IsNullOrEmpty(section.LegalFootnote))
                {
                    sb.AppendLine(section.LegalFootnote);
                    sb.AppendLine();
                }
            }

            sb.Append("전체 라이선스 원문은 게임 설치 폴더의 THIRD_PARTY_NOTICES.txt에 동봉되어 있습니다.");
            return sb.ToString();
        }
    }
}
