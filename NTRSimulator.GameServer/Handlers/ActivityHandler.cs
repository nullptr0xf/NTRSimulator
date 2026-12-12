using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Proto;
using NTRSimulator.GameServer.Services;

namespace NTRSimulator.GameServer.Handlers
{
    public sealed class ActivityHandler(ActivityScheduleService schedule) : ActivityHandlerBase
    {
        public override void HandlePlanActivity(CS_PlanActivity request, Connection connection)
        {
            switch (request.Type)
            {
                case 4:
                    connection.Send(new SC_PlanActivity
                    {
                        Type = 4,
                        ActiveIds = { },
                        NextIds = { },
                        ActivityPlan = { },
                        WillOpenPlans = { },
                    });
                    break;
                case 5:
                    connection.Send(new SC_PlanActivity
                    {
                        Type = 5,
                        ActiveIds = { 50063, 500261, 50064 },
                        NextIds = { },
                        ActivityPlan = { },
                        WillOpenPlans = { },
                    });
                    break;
                case 6:
                    connection.Send(1, BuildPlanActivity());
                    break;
                case 13:
                    connection.Send(new SC_PlanActivity
                    {
                        Type = 13,
                        ActiveIds = { 51079 },
                        NextIds = { 51080 },
                        ActivityPlan = { },
                        WillOpenPlans = { },
                    });
                    break;
                default:
                    connection.Send(new SC_PlanActivity { Type = request.Type });
                    break;
            }
        }

        /// <summary>
        /// Builds the main activity list from the client's own ActivityListData table
        /// (see <see cref="ActivityScheduleService"/> for the schedule modes).
        /// </summary>
        private SC_PlanActivity BuildPlanActivity()
        {
            var response = new SC_PlanActivity { Type = 6 };
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            foreach (ActivityWindow window in schedule.Build())
            {
                var plan = new ActivityPlan
                {
                    Id = window.Id,
                    OpenTime = window.OpenTime,
                    CloseTime = window.CloseTime,
                };

                foreach (uint arg in window.Args)
                    plan.Args.Add(arg);

                response.ActivityPlan.Add(plan);

                if (ActivityScheduleService.IsOpen(window, now))
                    response.ActiveIds.Add(window.Id);
                else if (window.OpenTime > now)
                    response.NextIds.Add(window.Id);
            }

            return response;
        }

        public override void HandleActivityGetMedium(CS_ActivityGetMedium request, Connection connection)
        {
                    connection.Send(new SC_ActivityGetMedium
                    {
                        FGMEGJPEJLM =
                        {
                            [1] = new DCNNGHIOOJM
                            {
                                State = 0,
                                Token = "3F13V8TC32",
                            },
                        },
                    });
        }

        public override void HandleGetActivityAmo(CS_GetActivityAmo request, Connection connection)
        {
                    connection.Send(new SC_GetActivityAmo
                    {
                        OOEJEHGFCLL = { },
                    });
        }

        public override void HandleGetActivityDailyFood(CS_GetActivityDailyFood request, Connection connection)
        {
                    connection.Send(new SC_GetActivityDailyFood
                    {
                        PLAKNGGJGPL =
                        {
                            [1] = new JMNBIFKFMLB
                            {
                                ENGFMGEEMBG = 1779508800,
                                State = false,
                            },
                            [2] = new JMNBIFKFMLB
                            {
                                ENGFMGEEMBG = 1779530400,
                                State = false,
                            },
                        },
                    });
        }

        public override void HandleGetActivityConversion(CS_GetActivityConversion request, Connection connection)
        {
                    connection.Send(new SC_GetActivityConversion
                    {
                        GIOIKFICGAE = new PKPJMDCFFKD
                        {
                            CurrId = 0,
                            FPAEHEGGAIH = false,
                        },
                    });
        }

        public override void HandleActivitySkinBargainInfo(CS_ActivitySkinBargainInfo request, Connection connection)
        {
                    connection.Send(new SC_ActivitySkinBargainInfo
                    {
                        Info = { },
                    });
        }

        public override void HandleActivityLotteryInfo(CS_ActivityLotteryInfo request, Connection connection)
        {
                    connection.Send(new SC_ActivityLotteryInfo()
                    {
                        BNKEKDKPCIE = { }
                    });
        }

        public override void HandleActivityBackOneTimeReward(CS_ActivityBackOneTimeReward request, Connection connection)
        {
            // SC_ActivityBackOneTimeReward carries no payload; receiving it is what
            // tells the client the "重逢礼物" claim went through. Without this reply the
            // 领取 button just spins forever with no feedback.
            connection.Send(new SC_ActivityBackOneTimeReward());
        }
    }
}
