using System;
using System.Linq;

namespace Kixha
{
    // Append-only indices in v5 packs. Selection is local to a single card and shot.
    public enum Operation
    {
        PlayerAt,
        Lock,
        ClearLock,
        Recall,
        Sight,
        ObstacleAt,
        Turn,
        ClearHits,
        CastMap,
        CastPlayers,
        ContactAt,
        ChooseHit,
        CancelHit,
        DefaultHit,
        Pass,
        Redirect,
        Destroy,
        Offset,
        IgnoreRig,
        Pause,
        Resume,
        AimX,
        AimY,
        Fire,
    }

    public enum Sense
    {
        Players,
        Exists,
        Alive,
        Self,
        Ally,
        Id,
        Team,
        HP,
        MaxHP,
        X,
        Y,
        VX,
        VY,
        DX,
        DY,
        Distance,
        Angle,
        ObstacleCount,
        ObstacleDistance,
        ObstaclePlayer,
        ObstacleAttack,
        Locked,
        Spread,
        Power,
        Multiplier,
        Contacts,
        Valid,
        Wall,
        Character,
        Owner,
        Friendly,
        Blocking,
        PointX,
        PointY,
        NX,
        NY,
        Depth,
        Ignore,
        Grace,
        Layer,
        Trigger,
        Rigid,
        Chosen,
        Bounces,
        StartX,
        StartY,
        Length,
        IncomingX,
        IncomingY,
        Surface,
        GunSpeed,
    }

    public static class Mechanics
    {
        public static readonly string[] Commands =
        {
            "플레이어 순번 읽기",
            "후보를 표적으로 기억",
            "표적 지우기",
            "기억한 표적 읽기",
            "후보까지 시야 검사",
            "장애물 순번 읽기",
            "방향 회전 °",
            "충돌 목록 비우기",
            "지형 검사 · 반경",
            "플레이어 검사 · 반경",
            "충돌 순번 읽기",
            "이 충돌 선택",
            "선택한 충돌 취소",
            "기본 충돌 처리",
            "무시하고 통과",
            "새 속도로 계속",
            "탄환 제거",
            "법선 방향 이동",
            "물체 무시 · 초",
            "이동 멈추기",
            "이동 재개",
            "발사 방향 X 정하기",
            "발사 방향 Y 정하기",
            "조준 발사 · 피해 배율",
        };
        public static readonly string[] Sensors =
        {
            "플레이어 수",
            "후보 있음",
            "생존 여부",
            "자기 자신",
            "같은 팀",
            "후보 ID",
            "후보 팀",
            "후보 체력",
            "후보 최대 체력",
            "후보 위치 X",
            "후보 위치 Y",
            "후보 속도 X",
            "후보 속도 Y",
            "후보까지 X",
            "후보까지 Y",
            "후보 거리",
            "조준 각도 °",
            "장애물 수",
            "장애물 거리",
            "장애물이 플레이어",
            "장애물이 공격체",
            "표적 기억 중",
            "탄환 분산",
            "기본 추진력",
            "이동 배율",
            "충돌 후보 수",
            "접점 있음",
            "지형 충돌",
            "플레이어 충돌",
            "발사자 충돌",
            "아군 충돌",
            "방어 중",
            "접점 X",
            "접점 Y",
            "법선 X",
            "법선 Y",
            "접점 거리",
            "무시 중인 물체",
            "발사 후 경과",
            "충돌 레이어",
            "트리거 여부",
            "강체 있음",
            "선택한 접점 있음",
            "누적 도탄",
            "검사 시작 X",
            "검사 시작 Y",
            "검사 거리",
            "입사 속도 X",
            "입사 속도 Y",
            "특수 표면",
            "무기 탄속 배율",
        };

        public static bool HasInput(int i) =>
            i >= (int)Operation.AimX
            || i == (int)Operation.PlayerAt
            || i == (int)Operation.ObstacleAt
            || i == (int)Operation.Turn
            || i == (int)Operation.CastMap
            || i == (int)Operation.CastPlayers
            || i == (int)Operation.ContactAt
            || i == (int)Operation.Offset
            || i == (int)Operation.IgnoreRig;

        public static bool Target(Node n) =>
            n.Kind == Op.Space
                ? n.Code < (int)Operation.ClearHits || n.Code >= (int)Operation.AimX
                : n.Code < (int)Sense.Contacts || n.Code == (int)Sense.GunSpeed;

        public static readonly string[] Presets =
        {
            "유도",
            "도탄 조준",
            "경로 검사",
            "벽 반사",
            "레이더",
        };

        static Node N(float v) => Node.N(v);

        static Node M(Sense s) => new Node(Op.Measure, (int)s);

        static Node S(int key) => new Node(Op.Sensor, key);

        static Node V(int key) => new Node(Op.Read, key);

        static Node B(int key) => new Node(Op.Current, 100 + key);

        static Node A(Operation op, Node n = null) => new Node(Op.Space, (int)op, 0, n);

        static Node Math2(int op, Node a, Node b) => new Node(Op.Math, op, 0, a, b);

        static Node Plus(Node a, Node b) => Math2(0, a, b);

        static Node Minus(Node a, Node b) => Math2(1, a, b);

        static Node Times(Node a, Node b) => Math2(2, a, b);

        static Node Div(Node a, Node b) => Math2(3, a, b);

        static Node Test(Node a, int sign, Node b) => new Node(Op.Compare, sign, 0, a, b);

        static Node Yes(Sense s) => Test(M(s), 2, N(1));

        static Node No(Sense s) => Test(M(s), 2, N(0));

        static Node Both(Node a, Node b) => new Node(Op.Logic, 0, 0, a, b);

        static Node If(Node condition, params Node[] body) =>
            new Node(Op.If, 0, 0, condition).With(body);

        static Node Each(Sense count, params Node[] body) =>
            new Node(Op.Repeat, 0, 0, M(count)).With(body);

        static Node Store(int key, Node value) => new Node(Op.Assign, key, 0, value);

        static Node Set(int key, Node value) => new Node(Op.Set, 100 + key, 0, value);

        static Node Scale(int key, Node value) => new Node(Op.Scale, 100 + key, 0, value);

        static Node Add(int key, Node value) => new Node(Op.Increase, 100 + key, 0, value);

        static int Local(Flow f, string title)
        {
            int i = 1;
            string name = title;
            while (f.Names.Contains(name))
                name = title + " " + (++i);
            return f.AddVariable(name, 0, true);
        }

        public static Node Insert(Flow f, int index)
        {
            var h =
                index == 4 ? Seek(f, false, true)
                : index < 2 ? Seek(f, index == 1)
                : index == 2 ? Sweep(f)
                : Bounce(f);
            var y = f
                .Scripts.Select(r =>
                    r.Y
                    + r.Walk()
                        .Where(b => !b.Expr)
                        .Sum(b =>
                            b.Kind == Op.If ? 172
                            : b.Kind == Op.Repeat ? 110
                            : b.Branch ? 95
                            : 56
                        )
                    + 78
                )
                .DefaultIfEmpty(48)
                .Max();
            f.Scripts.Add(h.At(44, Math.Min(49500, y)));
            return h;
        }

        // These are ordinary editable nodes, including every comparison and loop.
        static Node Sweep(Flow f)
        {
            int best = Local(f, "최단 접점");
            return Node.Make(Op.Hat, 9)
                .With(
                    A(Operation.ClearHits),
                    A(Operation.CastMap, N(0)),
                    A(Operation.CastPlayers, B(11)),
                    Store(best, N(100000)),
                    Each(
                        Sense.Contacts,
                        A(Operation.ContactAt, S(9)),
                        If(
                            Both(Yes(Sense.Valid), No(Sense.Ignore)),
                            If(
                                new Node(
                                    Op.Logic,
                                    1,
                                    0,
                                    No(Sense.Owner),
                                    Test(M(Sense.Grace), 4, N(.2f))
                                ),
                                If(
                                    Test(M(Sense.Depth), 0, V(best)),
                                    Store(best, M(Sense.Depth)),
                                    A(Operation.ChooseHit)
                                )
                            )
                        )
                    )
                );
        }

        static Node Bounce(Flow f)
        {
            int dot = Local(f, "입사 내적");
            Node Reflect(Sense velocity, Sense normal) =>
                Minus(M(velocity), Times(Times(N(2), V(dot)), M(normal)));
            return Node.Make(Op.Hat, 8)
                .With(
                    If(
                        Both(Yes(Sense.Wall), Test(B(17), 4, N(0))),
                        Store(
                            dot,
                            Plus(
                                Times(M(Sense.IncomingX), M(Sense.NX)),
                                Times(M(Sense.IncomingY), M(Sense.NY))
                            )
                        ),
                        Set(13, Reflect(Sense.IncomingX, Sense.NX)),
                        Set(14, Reflect(Sense.IncomingY, Sense.NY)),
                        Scale(13, B(18)),
                        Scale(14, B(18)),
                        Scale(1, B(19)),
                        Scale(2, B(19)),
                        Add(17, N(-1)),
                        A(Operation.Offset, N(.1f)),
                        A(Operation.Redirect)
                    )
                );
        }

        static Node Seek(Flow f, bool bounce, bool radar = false)
        {
            int best = Local(f, "최단 거리"),
                clear = Local(f, "시야 확보");
            var h = Node.Make(
                    Op.Hat,
                    radar ? 1
                        : bounce ? 10
                        : 7
                )
                .With(
                    A(Operation.ClearLock),
                    Store(best, N(radar ? 12 : 100000)),
                    Each(
                        Sense.Players,
                        A(Operation.PlayerAt, S(9)),
                        If(
                            Both(Yes(Sense.Alive), No(Sense.Ally)),
                            If(
                                Test(M(Sense.Distance), 0, V(best)),
                                A(Operation.Sight),
                                Store(clear, N(1)),
                                Each(
                                    Sense.ObstacleCount,
                                    A(Operation.ObstacleAt, S(9)),
                                    If(
                                        Both(No(Sense.ObstaclePlayer), No(Sense.ObstacleAttack)),
                                        Store(clear, N(0))
                                    )
                                ),
                                If(
                                    Test(V(clear), 2, N(1)),
                                    Store(best, M(Sense.Distance)),
                                    A(Operation.Lock)
                                )
                            )
                        )
                    ),
                    If(No(Sense.Locked), Node.Make(Op.Stop))
                );
            if (radar)
            {
                var compensation = Times(
                    Div(Math2(7, M(Sense.Distance), N(2)), M(Sense.GunSpeed)),
                    N(.015f)
                );
                return h.With(
                    new Node(Op.Repeat, 0, 0, N(1)).With(
                        new Node(Op.Wait, 0, 0, N(.1f)),
                        A(Operation.Recall),
                        If(No(Sense.Alive), Node.Make(Op.Stop)),
                        A(Operation.AimX, M(Sense.DX)),
                        A(Operation.AimY, Plus(M(Sense.DY), compensation)),
                        A(Operation.Fire, N(1))
                    )
                );
            }
            int x = Local(f, "조준 X"),
                y = Local(f, "조준 Y"),
                length = Local(f, "조준 길이"),
                speed = Local(f, "속력");
            if (bounce)
                h.With(
                    A(Operation.Pause),
                    A(Operation.IgnoreRig, N(.5f)),
                    new Node(Op.Wait, 0, 0, N(.1f)),
                    A(Operation.Resume)
                );
            h.With(
                A(Operation.Recall),
                If(No(Sense.Alive), Node.Make(Op.Stop)),
                Store(x, M(Sense.DX)),
                Store(y, M(Sense.DY)),
                Store(speed, Math2(8, B(13), B(14)))
            );
            if (bounce)
            {
                h.With(
                    Store(
                        y,
                        Plus(
                            V(y),
                            Times(
                                Times(Div(Math2(7, M(Sense.Distance), N(2.06f)), V(speed)), B(4)),
                                N(.012f)
                            )
                        )
                    ),
                    Store(length, Math2(8, V(x), V(y))),
                    Set(13, Times(Div(V(x), V(length)), V(speed))),
                    Set(14, Times(Div(V(y), V(length)), V(speed)))
                );
            }
            else
            {
                int drift = Local(f, "분산 보정"),
                    drag = Local(f, "감속 계수"),
                    thrust = Local(f, "추진량");
                h.With(
                    If(Test(M(Sense.Angle), 3, N(70)), Node.Make(Op.Stop)),
                    Store(drift, Times(Times(M(Sense.Spread), M(Sense.Distance)), N(2))),
                    Store(x, Plus(V(x), Times(Div(B(14), V(speed)), V(drift)))),
                    Store(y, Minus(V(y), Times(Div(B(13), V(speed)), V(drift)))),
                    Store(length, Math2(6, N(1), Math2(8, V(x), V(y)))),
                    Store(drag, Minus(N(1), Times(Times(M(Sense.Angle), S(13)), N(.05f)))),
                    Store(drag, Times(V(drag), Minus(N(1), Times(S(13), N(5))))),
                    Scale(13, V(drag)),
                    Scale(14, V(drag)),
                    Store(thrust, Times(Times(Times(S(13), M(Sense.Power)), N(.025f)), N(350))),
                    Add(13, Times(Div(V(x), V(length)), V(thrust))),
                    Add(14, Times(Div(V(y), V(length)), V(thrust))),
                    Add(14, Times(Times(S(13), B(4)), M(Sense.Multiplier)))
                );
            }
            return h;
        }
    }
}
