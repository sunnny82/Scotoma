namespace Scotoma.UI
{
    /// <summary>
    /// 인게임 크레딧 및 법적 라이선스 고지 화면(G6-02)에 표시되는 단일 출처 텍스트 카탈로그.
    /// 저장소 루트 THIRD_PARTY_NOTICES.txt와 동일하게 CC BY 4.0, CC0 1.0, 상용 스토어 EULA 및
    /// SIL Open Font License 1.1 전문을 수록합니다.
    /// </summary>
    public static class ScotomaCreditsCatalog
    {
        internal const string TeamNames = "노지섭 · 김태양";

        public static string BuildFullCreditsText()
        {
            return
                "SCOTOMA: Blind Angle (스코토마: 사각지대)\n" +
                "3D 1인칭 시선 역학 심리 공포 게임\n" +
                "제작 / Developed by " + TeamNames + "\n\n" +
                "============================================================\n" +
                "1. CREATIVE COMMONS ATTRIBUTION 4.0 (CC BY 4.0) — 12종\n" +
                "   License: https://creativecommons.org/licenses/by/4.0/\n" +
                "============================================================\n\n" +
                "01. \"Microscope\" by lionclaw0612\n" +
                "    https://sketchfab.com/3d-models/microscope-dd9e73d51edb43198bd40d0bbd2dd54e\n" +
                "    변경: 48cm 높이 보정, URP 재질 변환, 1K 텍스처, 흰색 도장\n\n" +
                "02. \"Laboratory Cabinet Storage | PBR Low poly | FREE\" by Naked Singularity Studio\n" +
                "    https://sketchfab.com/3d-models/laboratory-cabinet-storage-pbr-low-poly-free-6c5d3bde09dd4f55ad973d8429441190\n" +
                "    변경: 1.8m 높이 보정, URP 도장·유리 재질, 1K 텍스처, 단순 충돌체 (NoAI 준수)\n\n" +
                "03. \"Syringe\" by stfuaahil\n" +
                "    https://sketchfab.com/3d-models/syringe-324b3ed0026940808db353c8c6d7450e\n" +
                "    변경: 18cm 길이 보정, URP 유리·금속 재질, 1K 텍스처\n\n" +
                "04. \"Hospital Stretcher\" by Gunnar Correa\n" +
                "    https://sketchfab.com/3d-models/hospital-stretcher-a74239ec0dfe454a906c339071855d87\n" +
                "    변경: 2.1m 길이 보정, URP 재질 변환, 1K 텍스처\n\n" +
                "05. \"Kitchen Sink\" by HippoStance\n" +
                "    https://sketchfab.com/3d-models/kitchen-sink-504248ed68e3480a807aced6f002b2d5\n" +
                "    변경: 폭 1.25m 보정, URP 재질·마스크 패킹, 1K 텍스처\n\n" +
                "06. \"Desktop Computer\" by Tytan\n" +
                "    https://skfb.ly/6RCNx\n" +
                "    변경: URP 재질 변환, 화면 메시 분리(꺼진 상태), 크기·위치 보정\n\n" +
                "07. \"Old Filing Cabinet\" by Mik Santos\n" +
                "    https://skfb.ly/o6V8Q\n" +
                "    변경: URP 재질 변환, 텍스처 크기 제한, 크기·방향 보정\n\n" +
                "08. \"Simple Elevator with Animation\" by lhaegy.fu\n" +
                "    https://skfb.ly/oDAsr\n" +
                "    변경: GLB 부품 추출·프리팹화, URP 재질 변환, 고장 승강기 천장 개구부 가공\n\n" +
                "09. \"Free modular air duct kit\" by Just8\n" +
                "    https://skfb.ly/ox98F\n" +
                "    변경: Unity 좌표·UV 변환, 직선/곡선 프리팹 분리, URP 재질(2K), 내부 충돌체\n\n" +
                "10. \"Ladder, Railing and Flood Light Set Up\" by Dumokan Art (DudleyLong)\n" +
                "    https://skfb.ly/6UuUU  (https://sketchfab.com/DudleyLong)\n" +
                "    변경: 미터 단위 보정, 사다리·케이지 분리, URP 재질(1K)\n\n" +
                "11. \"Seguro Digital de Acceso - Security Entry Lock\" by franciscomedina77\n" +
                "    https://skfb.ly/oxQsw\n" +
                "    변경: FBX 변환, 높이 34cm로 보정, URP 재질 및 황색 표시등 적용\n\n" +
                "12. \"EC 135\" by GRIP420\n" +
                "    https://skfb.ly/67ZY7\n" +
                "    변경: URP 재질과 텍스처 변환, 옥상 착륙장에 맞춘 크기·배치, 로터 회전축 분리\n\n" +
                "============================================================\n" +
                "2. CC0 1.0 PUBLIC DOMAIN & STORE EULA 에셋\n" +
                "============================================================\n\n" +
                "- Poly Haven (CC0 1.0 — https://polyhaven.com/license):\n" +
                "  Mounted Fluorescent Lights, Office Notepads, Stationery Supplies, Modular Fire Escape,\n" +
                "  Chemistry Set, Medical Box, Metal Office Desk, Worn Metal Rack, School Chair,\n" +
                "  Vintage Radio Transceiver, Modular Electric Cables, Modular Industrial Pipes 01,\n" +
                "  Metal Tool Chest, Portable Generator, Power Box 01, Old Military Crate.\n\n" +
                "- AmbientCG (CC0 1.0 — https://docs.ambientcg.com/license/):\n" +
                "  Painted Plaster 017, Metal 032.\n\n" +
                "- Innerscene & tevy (CC0 1.0):\n" +
                "  Privacy curtain and ceiling track, Patient bedside cabinet, Folded Towel Stack.\n\n" +
                "- RetroStyle Games: Gas & Dash FREE (Unity Asset Store EULA),\n" +
                "  Turnstile Fare Gate / Subway Vending Machine (Fab License).\n" +
                "- Factory props: Electrical shield (Unity Asset Store EULA).\n" +
                "- DNK_DEV: PBR - Hospital Horror Pack. Free v1.2 (Unity Asset Store EULA, ID 80117).\n\n" +
                "============================================================\n" +
                "3. FONT SOFTWARE — SIL OPEN FONT LICENSE VERSION 1.1\n" +
                "============================================================\n\n" +
                "Scotoma Terminal is a subset of Noto Sans KR.\n" +
                "Noto Sans SC (CJK JP/ZH UI Font) — © 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source' (SIL OFL 1.1).\n" +
                "IBM Plex Sans KR — Copyright © 2021 IBM Corp. (SIL OFL 1.1).\n" +
                "Gowun Batang — Copyright © 2021 The Gowun Project Authors (SIL OFL 1.1).\n\n" +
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
                "THE FONT SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND.\n" +
                "\n[발걸음 효과음 / Footstep audio]\n" +
                "\"Footsteps on different surfaces\" by congusbongus\n" +
                "https://opengameart.org/content/footsteps-on-different-surfaces\n" +
                "콘크리트·타일: swuing (footstep-concrete.wav), ceberation (Squeaky footstep.wav), CC BY 3.0\n" +
                "https://freesound.org/people/swuing/sounds/38873/\n" +
                "https://freesound.org/people/ceberation/sounds/235524/\n" +
                "https://creativecommons.org/licenses/by/3.0/\n" +
                "철판: Eelke (fboots on aluminum ladder 01), CC BY 4.0\n" +
                "https://freesound.org/people/Eelke/sounds/462598/\n" +
                "https://creativecommons.org/licenses/by/4.0/\n" +
                "매트: MindlessTrails (FootstepsCarpet.wav), CC0 1.0\n" +
                "https://freesound.org/people/MindlessTrails/sounds/509534/\n" +
                "https://creativecommons.org/publicdomain/zero/1.0/\n" +
                "변경: 개별 소리 선택·분리, 파일명 및 재생 규칙 변경, 매트 모노 변환·페이드 및 레벨 보정.\n\n" +
                "[배경음악 / Background music]\n" +
                "AI 생성 배경음악 3곡 / AI-generated background music, Takes 01–03\n\n" +
                "※ 전체 라이선스 원문은 게임 설치 폴더의 THIRD_PARTY_NOTICES.txt에 동봉되어 있습니다.";
        }
    }
}
