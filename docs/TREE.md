# TREE — Cây thư mục (tự sinh, không sửa tay)

> Sinh bằng `node scripts/tree.mjs` từ gốc repo; CI báo lỗi nếu file này lệch với repo.
> Ý nghĩa từng thư mục / lớp: [`CONVENTIONS.md`](CONVENTIONS.md) §1. Thư mục kết thúc bằng `/`.

```text
.
├── .agents/
│   └── skills/
│       ├── fbus-plan/
│       │   └── SKILL.md
│       └── fbus-status/
│           └── SKILL.md
├── .claude/
│   └── skills/
│       ├── fbus-plan/
│       │   └── SKILL.md
│       └── fbus-status/
│           └── SKILL.md
├── .github/
│   ├── ISSUE_TEMPLATE/
│   │   └── feature.yml
│   ├── workflows/
│   │   ├── auto-merge.yml
│   │   └── ci.yml
│   └── pull_request_template.md
├── backend/
│   ├── FBus.Api/
│   │   ├── BackgroundJobs/
│   │   │   ├── PickupReminderWorker.cs
│   │   │   └── TripLockWorker.cs
│   │   ├── Common/
│   │   │   ├── ApiResponse.cs
│   │   │   ├── AppException.cs
│   │   │   ├── AuthExtensions.cs
│   │   │   ├── ErrorCodes.cs
│   │   │   ├── ErrorHandlingMiddleware.cs
│   │   │   ├── TripVehicleDto.cs
│   │   │   ├── ValidationErrors.cs
│   │   │   └── WaitlistPromoter.cs
│   │   ├── Features/
│   │   │   ├── Auth/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── AuthController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   ├── AuthResponse.cs
│   │   │   │   │   ├── DevLoginRequest.cs
│   │   │   │   │   └── GoogleLoginRequest.cs
│   │   │   │   ├── Options/
│   │   │   │   │   ├── GoogleAuthOptions.cs
│   │   │   │   │   └── JwtOptions.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── AuthRepository.cs
│   │   │   │   └── Services/
│   │   │   │       ├── AuthService.cs
│   │   │   │       ├── GoogleTokenValidator.cs
│   │   │   │       ├── IGoogleTokenValidator.cs
│   │   │   │       └── JwtTokenGenerator.cs
│   │   │   ├── Bookings/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── BookingsController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   ├── CancelBookingResponse.cs
│   │   │   │   │   ├── CreateBookingRequest.cs
│   │   │   │   │   ├── CreateBookingResponse.cs
│   │   │   │   │   ├── MyBookingResponse.cs
│   │   │   │   │   └── SwitchTripDtos.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── BookingRepository.cs
│   │   │   │   └── Services/
│   │   │   │       └── BookingService.cs
│   │   │   ├── Coordinator/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── CoordinatorController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   └── CoordinatorDtos.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── CoordinatorRepository.cs
│   │   │   │   └── Services/
│   │   │   │       └── CoordinatorService.cs
│   │   │   ├── Notifications/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── NotificationsController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   └── NotificationDtos.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── NotificationRepository.cs
│   │   │   │   └── Services/
│   │   │   │       └── NotificationService.cs
│   │   │   ├── Routing/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── RoutingController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   └── RoutingDtos.cs
│   │   │   │   ├── Options/
│   │   │   │   │   └── OpenRouteServiceOptions.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── RoutingRepository.cs
│   │   │   │   └── Services/
│   │   │   │       ├── IRouteProvider.cs
│   │   │   │       ├── OpenRouteServiceClient.cs
│   │   │   │       └── RoutingService.cs
│   │   │   ├── Stops/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── StopsController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   ├── CreateStopRequest.cs
│   │   │   │   │   ├── StopResponse.cs
│   │   │   │   │   └── UpdateStopRequest.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── StopRepository.cs
│   │   │   │   └── Services/
│   │   │   │       └── StopService.cs
│   │   │   ├── Students/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── StudentsController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   └── StudentDtos.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── StudentRepository.cs
│   │   │   │   └── Services/
│   │   │   │       └── StudentService.cs
│   │   │   ├── Trips/
│   │   │   │   ├── Controllers/
│   │   │   │   │   └── TripsController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   ├── CancelTripRequest.cs
│   │   │   │   │   ├── ChangeTripVehicleRequest.cs
│   │   │   │   │   ├── CreateTripRequest.cs
│   │   │   │   │   ├── DraftTripDtos.cs
│   │   │   │   │   ├── RescheduleTripRequest.cs
│   │   │   │   │   ├── TripSearchQuery.cs
│   │   │   │   │   └── TripSummaryResponse.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── TripRepository.cs
│   │   │   │   └── Services/
│   │   │   │       ├── TripService.cs
│   │   │   │       └── TripSlotSchedule.cs
│   │   │   ├── Vehicles/
│   │   │   │   ├── Controllers/
│   │   │   │   │   ├── VehicleSuggestionsController.cs
│   │   │   │   │   └── VehiclesController.cs
│   │   │   │   ├── Dtos/
│   │   │   │   │   ├── VehicleDtos.cs
│   │   │   │   │   └── VehicleSuggestionDtos.cs
│   │   │   │   ├── Options/
│   │   │   │   │   └── FleetOptions.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   └── VehicleRepository.cs
│   │   │   │   └── Services/
│   │   │   │       ├── AssignmentSolver.cs
│   │   │   │       ├── VehicleService.cs
│   │   │   │       └── VehicleSuggestionService.cs
│   │   │   └── Violations/
│   │   │       ├── Controllers/
│   │   │       │   └── ViolationsController.cs
│   │   │       ├── Dtos/
│   │   │       │   └── ViolationDtos.cs
│   │   │       ├── Repositories/
│   │   │       │   └── ViolationRepository.cs
│   │   │       └── Services/
│   │   │           └── ViolationService.cs
│   │   ├── Infrastructure/
│   │   │   ├── Configurations/
│   │   │   │   ├── BookingConfiguration.cs
│   │   │   │   ├── NoShowViolationConfiguration.cs
│   │   │   │   ├── NotificationConfiguration.cs
│   │   │   │   ├── StopConfiguration.cs
│   │   │   │   ├── StopRouteConfiguration.cs
│   │   │   │   ├── TripConfiguration.cs
│   │   │   │   ├── UserConfiguration.cs
│   │   │   │   └── VehicleConfiguration.cs
│   │   │   ├── Entities/
│   │   │   │   ├── Booking.cs
│   │   │   │   ├── NoShowViolation.cs
│   │   │   │   ├── Notification.cs
│   │   │   │   ├── Stop.cs
│   │   │   │   ├── StopRoute.cs
│   │   │   │   ├── Trip.cs
│   │   │   │   ├── User.cs
│   │   │   │   └── Vehicle.cs
│   │   │   ├── Migrations/
│   │   │   │   ├── 20261201165725_20261201_InitialSchema.Designer.cs
│   │   │   │   ├── 20261201165725_20261201_InitialSchema.cs
│   │   │   │   ├── 20261201171531_AddBookingQueueSeqUniqueIndex.Designer.cs
│   │   │   │   ├── 20261201171531_AddBookingQueueSeqUniqueIndex.cs
│   │   │   │   ├── 20261202121014_AddNotifications.Designer.cs
│   │   │   │   ├── 20261202121014_AddNotifications.cs
│   │   │   │   ├── 20261202151120_AddNoShowViolations.Designer.cs
│   │   │   │   ├── 20261202151120_AddNoShowViolations.cs
│   │   │   │   ├── 20261203081943_AddVehiclesAndTripDraft.Designer.cs
│   │   │   │   ├── 20261203081943_AddVehiclesAndTripDraft.cs
│   │   │   │   ├── 20261203171951_AddStopCoordinatesAndRoutes.Designer.cs
│   │   │   │   ├── 20261203171951_AddStopCoordinatesAndRoutes.cs
│   │   │   │   ├── 20261203215811_AddVehicleFuelAndSpeed.Designer.cs
│   │   │   │   ├── 20261203215811_AddVehicleFuelAndSpeed.cs
│   │   │   │   └── AppDbContextModelSnapshot.cs
│   │   │   ├── AppDbContext.cs
│   │   │   ├── DatabaseSeeder.cs
│   │   │   └── DemoScenarioSeeder.cs
│   │   ├── Properties/
│   │   │   └── launchSettings.json
│   │   ├── .env.example
│   │   ├── FBus.Api.csproj
│   │   ├── Program.cs
│   │   ├── appsettings.Development.json
│   │   └── appsettings.json
│   ├── FBus.Tests/
│   │   ├── BackgroundJobs/
│   │   │   ├── PickupReminderWorkerTests.cs
│   │   │   └── TripLockWorkerTests.cs
│   │   ├── Common/
│   │   │   ├── ErrorCodesTests.cs
│   │   │   └── ErrorHandlingMiddlewareTests.cs
│   │   ├── Features/
│   │   │   ├── Auth/
│   │   │   │   ├── AuthIntegrationTests.cs
│   │   │   │   ├── AuthPipelineTests.cs
│   │   │   │   ├── AuthWebApplicationFactory.cs
│   │   │   │   └── FakeGoogleTokenValidator.cs
│   │   │   ├── Bookings/
│   │   │   │   ├── BookingsIntegrationTests.cs
│   │   │   │   ├── BookingsWebApplicationFactory.cs
│   │   │   │   ├── CancelBookingIntegrationTests.cs
│   │   │   │   ├── MyBookingsIntegrationTests.cs
│   │   │   │   └── SwitchTripIntegrationTests.cs
│   │   │   ├── Coordinator/
│   │   │   │   ├── CompleteTripIntegrationTests.cs
│   │   │   │   └── CoordinatorIntegrationTests.cs
│   │   │   ├── Notifications/
│   │   │   │   └── NotificationsIntegrationTests.cs
│   │   │   ├── Routing/
│   │   │   │   ├── OpenRouteServiceClientTests.cs
│   │   │   │   └── RoutingIntegrationTests.cs
│   │   │   ├── Stops/
│   │   │   │   ├── StopsIntegrationTests.cs
│   │   │   │   └── StopsWebApplicationFactory.cs
│   │   │   ├── Students/
│   │   │   │   └── StudentsSearchIntegrationTests.cs
│   │   │   ├── Trips/
│   │   │   │   ├── AdminTripCancelIntegrationTests.cs
│   │   │   │   ├── AdminTripEditMatrixIntegrationTests.cs
│   │   │   │   ├── AdminTripRescheduleIntegrationTests.cs
│   │   │   │   ├── AdminTripVehicleChangeIntegrationTests.cs
│   │   │   │   ├── AdminTripsIntegrationTests.cs
│   │   │   │   ├── TripDraftLifecycleIntegrationTests.cs
│   │   │   │   ├── TripTestSupport.cs
│   │   │   │   ├── TripsIntegrationTests.cs
│   │   │   │   └── TripsWebApplicationFactory.cs
│   │   │   ├── Vehicles/
│   │   │   │   ├── AdminVehiclesIntegrationTests.cs
│   │   │   │   ├── AssignmentSolverTests.cs
│   │   │   │   ├── VehicleSuggestionsIntegrationTests.cs
│   │   │   │   └── VehiclesWebApplicationFactory.cs
│   │   │   └── Violations/
│   │   │       ├── ViolationsIntegrationTests.cs
│   │   │       └── ViolationsWebApplicationFactory.cs
│   │   ├── Infrastructure/
│   │   │   ├── DatabaseSmokeTests.cs
│   │   │   ├── DemoScenarioSeederTests.cs
│   │   │   ├── PostgresFixture.cs
│   │   │   └── SchemaConstraintsTests.cs
│   │   └── FBus.Tests.csproj
│   ├── .gitignore
│   ├── FBus.slnx
│   └── global.json
├── docs/
│   ├── architecture/
│   │   └── vehicles-fleet-design.md
│   ├── evidence/
│   │   ├── mcp/
│   │   │   ├── 01-danh-sach-chuyen-demo.png
│   │   │   ├── 02-so-sanh-cuu-hang-cho.png
│   │   │   ├── 03-so-sanh-eta-lech.png
│   │   │   ├── 04-sau-khi-ap-dung-con-5-goi-y.png
│   │   │   └── README.md
│   │   └── ai-workflow.md
│   ├── guides/
│   │   ├── demo-runbook.md
│   │   ├── demo-workflows.md
│   │   ├── mcp.md
│   │   └── nhap-toa-do-tram.md
│   ├── product/
│   │   └── vehicles-fleet-management.md
│   ├── superpowers/
│   │   ├── plans/
│   │   │   ├── 2026-12-03-fbus-fleet-draft-guards-plan-3.md
│   │   │   ├── 2026-12-03-map-and-eta-plan.md
│   │   │   └── 2026-12-04-journey-suggestion-plan.md
│   │   └── specs/
│   │       ├── 2026-11-30-tech-stack-conventions-workflow-design.md
│   │       ├── 2026-12-03-map-and-eta-design.md
│   │       ├── 2026-12-04-journey-suggestion-design.md
│   │       └── 2026-12-04-vehicle-suggestions-design.md
│   ├── 01-TOPIC.md
│   ├── 02-BUSINESS-RULES.md
│   ├── 03-USER-STORIES-AND-USE-CASES.md
│   ├── 04-DATA-DICTIONARY.md
│   ├── 05-API-SPEC.md
│   ├── 06-PLAN.md
│   ├── 07-TECH-STACK.md
│   ├── 08-MAIN-FEATURES.md
│   ├── 09-UX-IMPROVEMENTS-AND-REMEDIATION.md
│   ├── CONVENTIONS.md
│   ├── TEAM.md
│   ├── TREE.md
│   └── WORKFLOW.md
├── frontend/
│   ├── e2e/
│   │   ├── admin-stops.spec.ts
│   │   ├── admin-trips.spec.ts
│   │   ├── admin-vehicle-suggestions.spec.ts
│   │   ├── admin-vehicles.spec.ts
│   │   ├── admin-violations.spec.ts
│   │   ├── auth.spec.ts
│   │   ├── coordinator.spec.ts
│   │   ├── fixtures.ts
│   │   ├── journey-helpers.spec.ts
│   │   ├── journey.spec.ts
│   │   ├── my-tickets.spec.ts
│   │   ├── notifications.spec.ts
│   │   └── student-trips.spec.ts
│   ├── public/
│   │   ├── images/
│   │   │   └── login-bg.jpg
│   │   └── favicon.svg
│   ├── src/
│   │   ├── api/
│   │   │   ├── client.ts
│   │   │   └── schema.d.ts
│   │   ├── app/
│   │   │   ├── App.tsx
│   │   │   ├── providers.tsx
│   │   │   └── router.tsx
│   │   ├── features/
│   │   │   ├── auth/
│   │   │   │   ├── components/
│   │   │   │   │   ├── DevLoginPanel.tsx
│   │   │   │   │   └── GoogleLoginButton.tsx
│   │   │   │   ├── hooks/
│   │   │   │   │   ├── useAuth.ts
│   │   │   │   │   ├── useDevLogin.ts
│   │   │   │   │   └── useGoogleLogin.ts
│   │   │   │   ├── pages/
│   │   │   │   │   └── LoginPage.tsx
│   │   │   │   ├── services/
│   │   │   │   │   └── auth.service.ts
│   │   │   │   ├── store.ts
│   │   │   │   └── types.ts
│   │   │   ├── bookings/
│   │   │   │   ├── components/
│   │   │   │   │   ├── BookingCard.tsx
│   │   │   │   │   ├── CancelBookingDialog.tsx
│   │   │   │   │   └── SwitchTripDialog.tsx
│   │   │   │   ├── hooks/
│   │   │   │   │   ├── useCancelBooking.ts
│   │   │   │   │   ├── useMyBookings.ts
│   │   │   │   │   └── useSwitchTrip.ts
│   │   │   │   ├── pages/
│   │   │   │   │   └── MyTicketsPage.tsx
│   │   │   │   ├── services/
│   │   │   │   │   └── bookings.service.ts
│   │   │   │   └── types.ts
│   │   │   ├── coordinator/
│   │   │   │   ├── components/
│   │   │   │   │   └── CompleteTripDialog.tsx
│   │   │   │   ├── hooks/
│   │   │   │   │   ├── useBoardingActions.ts
│   │   │   │   │   └── useCoordinatorRoster.ts
│   │   │   │   ├── pages/
│   │   │   │   │   ├── CoordinatorRosterPage.tsx
│   │   │   │   │   └── CoordinatorTripsPage.tsx
│   │   │   │   ├── services/
│   │   │   │   │   └── coordinator.service.ts
│   │   │   │   └── types.ts
│   │   │   ├── notifications/
│   │   │   │   ├── components/
│   │   │   │   │   └── NotificationBell.tsx
│   │   │   │   ├── hooks/
│   │   │   │   │   └── useNotifications.ts
│   │   │   │   ├── pages/
│   │   │   │   │   └── NotificationsPage.tsx
│   │   │   │   ├── services/
│   │   │   │   │   └── notifications.service.ts
│   │   │   │   └── types.ts
│   │   │   ├── stops/
│   │   │   │   ├── components/
│   │   │   │   │   ├── CoordinateFields.tsx
│   │   │   │   │   ├── CreateStopDialog.tsx
│   │   │   │   │   ├── EditStopDialog.tsx
│   │   │   │   │   └── StopRouteInfo.tsx
│   │   │   │   ├── hooks/
│   │   │   │   │   ├── useCreateStop.ts
│   │   │   │   │   ├── useRefreshStopRoute.ts
│   │   │   │   │   ├── useStopRoutes.ts
│   │   │   │   │   ├── useStops.ts
│   │   │   │   │   └── useUpdateStop.ts
│   │   │   │   ├── pages/
│   │   │   │   │   └── AdminStopsPage.tsx
│   │   │   │   ├── services/
│   │   │   │   │   └── stop.service.ts
│   │   │   │   └── coordinates.ts
│   │   │   ├── trips/
│   │   │   │   ├── components/
│   │   │   │   │   ├── CancelTripDialog.tsx
│   │   │   │   │   ├── ChangeVehicleDialog.tsx
│   │   │   │   │   ├── DeleteDraftTripDialog.tsx
│   │   │   │   │   ├── EditDraftTripDialog.tsx
│   │   │   │   │   ├── JourneyStopCard.tsx
│   │   │   │   │   ├── OpenTripForm.tsx
│   │   │   │   │   ├── RescheduleTripDialog.tsx
│   │   │   │   │   ├── SlotIcon.tsx
│   │   │   │   │   ├── TransitEmbed.tsx
│   │   │   │   │   ├── TripCard.tsx
│   │   │   │   │   ├── TripRouteDialog.tsx
│   │   │   │   │   └── TripSearchFiltersBar.tsx
│   │   │   │   ├── hooks/
│   │   │   │   │   ├── useActiveStops.ts
│   │   │   │   │   ├── useBookTrip.ts
│   │   │   │   │   ├── useCancelTrip.ts
│   │   │   │   │   ├── useChangeTripVehicle.ts
│   │   │   │   │   ├── useCreateTrip.ts
│   │   │   │   │   ├── useDraftTripActions.ts
│   │   │   │   │   ├── useJourneyTrips.ts
│   │   │   │   │   ├── useRescheduleTrip.ts
│   │   │   │   │   ├── useSearchTrips.ts
│   │   │   │   │   ├── useStopRoutes.ts
│   │   │   │   │   └── useTripsByDate.ts
│   │   │   │   ├── pages/
│   │   │   │   │   ├── AdminTripsPage.tsx
│   │   │   │   │   ├── JourneyPage.tsx
│   │   │   │   │   └── StudentTripsPage.tsx
│   │   │   │   ├── services/
│   │   │   │   │   └── trip.service.ts
│   │   │   │   ├── journey.ts
│   │   │   │   └── types.ts
│   │   │   ├── vehicles/
│   │   │   │   ├── components/
│   │   │   │   │   ├── SuggestionComparisonDialog.tsx
│   │   │   │   │   ├── VehicleFormDialog.tsx
│   │   │   │   │   └── VehicleSuggestionsPanel.tsx
│   │   │   │   ├── hooks/
│   │   │   │   │   ├── useVehicleSuggestions.ts
│   │   │   │   │   └── useVehicles.ts
│   │   │   │   ├── pages/
│   │   │   │   │   └── AdminVehiclesPage.tsx
│   │   │   │   ├── services/
│   │   │   │   │   └── vehicles.service.ts
│   │   │   │   └── types.ts
│   │   │   └── violations/
│   │   │       ├── components/
│   │   │       │   ├── StudentViolationsPanel.tsx
│   │   │       │   └── UnbanStudentDialog.tsx
│   │   │       ├── hooks/
│   │   │       │   └── useViolations.ts
│   │   │       ├── pages/
│   │   │       │   └── AdminViolationsPage.tsx
│   │   │       ├── services/
│   │   │       │   └── violations.service.ts
│   │   │       └── types.ts
│   │   ├── shared/
│   │   │   ├── components/
│   │   │   │   ├── ui/
│   │   │   │   │   ├── badge.tsx
│   │   │   │   │   ├── button.tsx
│   │   │   │   │   ├── card.tsx
│   │   │   │   │   ├── dialog.tsx
│   │   │   │   │   ├── input.tsx
│   │   │   │   │   ├── label.tsx
│   │   │   │   │   ├── select.tsx
│   │   │   │   │   └── table.tsx
│   │   │   │   ├── CoordinatePickerMap.tsx
│   │   │   │   ├── CuteBusIllustration.tsx
│   │   │   │   ├── FBusLogo.tsx
│   │   │   │   ├── RouteMap.tsx
│   │   │   │   └── VehicleBadge.tsx
│   │   │   ├── guards/
│   │   │   │   ├── GuestRoute.tsx
│   │   │   │   └── ProtectedRoute.tsx
│   │   │   ├── layouts/
│   │   │   │   ├── AdminLayout.tsx
│   │   │   │   ├── AppShell.tsx
│   │   │   │   ├── CoordinatorLayout.tsx
│   │   │   │   └── StudentLayout.tsx
│   │   │   ├── lib/
│   │   │   │   └── utils.ts
│   │   │   ├── pages/
│   │   │   │   ├── ForbiddenPage.tsx
│   │   │   │   ├── NotFoundPage.tsx
│   │   │   │   └── PlaceholderPage.tsx
│   │   │   └── errorMessages.ts
│   │   ├── index.css
│   │   └── main.tsx
│   ├── .env.example
│   ├── .gitignore
│   ├── .oxlintrc.json
│   ├── .prettierignore
│   ├── .prettierrc.json
│   ├── components.json
│   ├── index.html
│   ├── package.json
│   ├── playwright.config.ts
│   ├── tsconfig.app.json
│   ├── tsconfig.e2e.json
│   ├── tsconfig.json
│   ├── tsconfig.node.json
│   └── vite.config.ts
├── open-sdlc-skills/
├── scripts/
│   ├── demo-check.mjs
│   └── tree.mjs
├── .editorconfig
├── .env.example
├── .gitattributes
├── .gitignore
├── .mcp.json
├── AGENTS.md
├── CLAUDE.md
├── README.md
├── docker-compose.yml
└── dotnet-tools.json
```
