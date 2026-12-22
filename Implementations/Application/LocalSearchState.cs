using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

/// <summary>
/// Het weekplan als gelinkte lijsten: elk bezoek is een knoop met een vorige en een volgende knoop in zijn rit.
/// Een rit loopt van stort naar stort. Elke truckdag heeft een vast aantal ritten; een lege rit kost niets.
/// Een buurbeweging rekent alleen het kostenverschil uit en past het plan pas aan als hij is geaccepteerd.
/// </summary>
internal sealed class LocalSearchState
{
    // Minuten speling op de daglimiet, zodat een afrondingsverschil met de checker geen route ongeldig maakt.
    private const double TimeMargin = 0.001;

    private readonly Random _random;
    private readonly CollectionPlan _initialPlan;
    private readonly double[,] _minutes;
    private readonly double _dumpMinutes;
    private readonly double _maxMinutes;
    private readonly int _capacity;
    private readonly int _truckCount;
    private readonly int _tripsPerTruckDay;
    private readonly int _tripCount;
    private readonly int _visitCount;

    // Per knoop. De eerste _visitCount knopen zijn bezoeken; daarna volgt per rit een begin- en eindknoop op de stort.
    private readonly int[] _previous;
    private readonly int[] _next;
    private readonly int[] _trip;
    private readonly int[] _location;
    private readonly int[] _volume;
    private readonly int[] _order;
    private readonly double[] _service;

    // Per order. De bezoeken van één order zijn opeenvolgende knopen vanaf _firstVisit.
    private readonly int[] _orderId;
    private readonly int[] _firstVisit;
    private readonly int[] _frequency;
    private readonly int[] _dayMask;
    private readonly double[] _penalty;

    // Ingeplande orders staan vooraan in _orderList; zo kost een willekeurige (on)geplande order geen zoekwerk.
    private readonly int[] _orderList;
    private readonly int[] _orderPosition;
    private int _plannedCount;

    private readonly int[][][] _patterns = new int[5][][];
    private readonly bool[,] _allowedMask = new bool[5, 32];

    private readonly int[] _load;
    private readonly int[] _stopCount;
    private readonly double[] _truckDayMinutes;
    private readonly int[] _bestNext;
    private double _cost;
    private double _bestCost;

    public double Temperature { get; set; }

    public LocalSearchState(ProblemInstance problem, CollectionPlan initialPlan, Random random)
    {
        _random = random;
        _initialPlan = initialPlan;
        var rules = problem.Rules;
        _minutes = problem.Distances.Values;
        _dumpMinutes = rules.DumpDuration.TotalMinutes;
        _maxMinutes = RouteTimeCalculator.GetMaximumShiftMinutes(problem) - TimeMargin;
        // Hele liters vóór persen: zo is de lading een geheel getal en ontstaat er geen afrondingsfout.
        _capacity = (int)Math.Round(rules.TruckCapacityLitresAfterCompaction / rules.WasteCompressionRatio);
        _truckCount = rules.TruckCount;

        var matrixIndex = problem.Distances.MatrixNodeIds
            .Select((nodeId, index) => (nodeId, index))
            .ToDictionary(item => item.nodeId, item => item.index);
        var addresses = problem.AddressesById.Values.OrderBy(address => address.Id).ToArray();
        _visitCount = addresses.Sum(address => address.RequiredVisitsPerWeek);
        // Drie ritten per truckdag geeft de zoekmethode ruimte voor een extra stortmoment.
        _tripsPerTruckDay = Math.Max(3, initialPlan.Routes
            .Select(route => route.IntermediateAddressIds.Count(id => id == 0) + 1)
            .DefaultIfEmpty(0)
            .Max());
        _tripCount = Enum.GetValues<CollectionDay>().Length * _truckCount * _tripsPerTruckDay;

        var nodeCount = _visitCount + 2 * _tripCount;
        _previous = new int[nodeCount];
        _next = new int[nodeCount];
        _trip = new int[nodeCount];
        _location = new int[nodeCount];
        _volume = new int[nodeCount];
        _order = new int[nodeCount];
        _service = new double[nodeCount];
        _orderId = new int[addresses.Length];
        _firstVisit = new int[addresses.Length];
        _frequency = new int[addresses.Length];
        _dayMask = new int[addresses.Length];
        _penalty = new double[addresses.Length];
        _orderList = new int[addresses.Length];
        _orderPosition = new int[addresses.Length];
        _load = new int[_tripCount];
        _stopCount = new int[_tripCount];
        _truckDayMinutes = new double[_tripCount / _tripsPerTruckDay];

        foreach (var rule in rules.PickupFrequencyRules)
        {
            _patterns[rule.VisitsPerWeek] = rule.AllowedPatterns
                .Select(pattern => pattern.Days.Select(day => (int)day).Order().ToArray())
                .ToArray();
            foreach (var days in _patterns[rule.VisitsPerWeek])
            {
                _allowedMask[rule.VisitsPerWeek, days.Sum(day => 1 << day)] = true;
            }
        }

        for (var trip = 0; trip < _tripCount; trip++)
        {
            _next[Head(trip)] = Tail(trip);
            _previous[Tail(trip)] = Head(trip);
            _trip[Head(trip)] = _trip[Tail(trip)] = trip;
            _location[Head(trip)] = _location[Tail(trip)] = matrixIndex[rules.DepotNodeId];
        }

        var orderIndexById = new Dictionary<int, int>();
        var node = 0;
        for (var order = 0; order < addresses.Length; order++)
        {
            var address = addresses[order];
            orderIndexById[address.Id] = order;
            _orderId[order] = address.Id;
            _firstVisit[order] = node;
            _frequency[order] = address.RequiredVisitsPerWeek;
            _penalty[order] = rules.IncorrectServicePenaltyMultiplier
                * address.RequiredVisitsPerWeek
                * address.ServiceDuration.TotalMinutes;
            _orderList[order] = _orderPosition[order] = order;

            for (var visit = 0; visit < address.RequiredVisitsPerWeek; visit++, node++)
            {
                _order[node] = order;
                _trip[node] = -1;
                _location[node] = matrixIndex[address.MatrixNodeId];
                _volume[node] = (int)Math.Round(address.WasteVolumeLitresPerVisit);
                _service[node] = address.ServiceDuration.TotalMinutes;
            }
        }

        var placed = new int[addresses.Length];
        foreach (var route in initialPlan.Routes)
        {
            var trip = ((int)route.Day * _truckCount + route.TruckId) * _tripsPerTruckDay;
            foreach (var addressId in route.IntermediateAddressIds)
            {
                if (addressId == 0)
                {
                    trip++;
                    continue;
                }

                var order = orderIndexById[addressId];
                if (placed[order] == _frequency[order])
                {
                    throw new InvalidOperationException($"Beginplan bezoekt order {addressId} te vaak.");
                }

                var visit = _firstVisit[order] + placed[order]++;
                var after = _previous[Tail(trip)];
                Insert(visit, after, InsertDelta(visit, after));
                _dayMask[order] |= 1 << (int)route.Day;
            }
        }

        for (var order = 0; order < addresses.Length; order++)
        {
            if (placed[order] == _frequency[order])
            {
                SetPlanned(order, true);
            }
            else if (placed[order] != 0)
            {
                throw new InvalidOperationException($"Beginplan bezoekt order {_orderId[order]} maar deels.");
            }
            else
            {
                _cost += _penalty[order];
            }
        }

        _cost += _truckDayMinutes.Sum();
        _bestCost = _cost;
        _bestNext = (int[])_next.Clone();
    }

    /// <summary>Plant een niet-bezochte order in: alle bezoeken tegelijk, volgens één toegestaan dagpatroon.</summary>
    public void TryAdd()
    {
        if (_plannedCount == _orderList.Length)
        {
            return;
        }

        var order = _orderList[_random.Next(_plannedCount, _orderList.Length)];
        var frequency = _frequency[order];
        var pattern = _patterns[frequency][_random.Next(_patterns[frequency].Length)];
        Span<int> after = stackalloc int[frequency];
        Span<double> deltas = stackalloc double[frequency];
        var delta = -_penalty[order];
        var mask = 0;

        // De bezoeken vallen op verschillende dagen, dus ze raken elk een andere rit en truckdag.
        for (var visit = 0; visit < frequency; visit++)
        {
            do
            {
                after[visit] = RandomPosition();
            }
            while (DayOf(_trip[after[visit]]) != pattern[visit]);

            var node = _firstVisit[order] + visit;
            var trip = _trip[after[visit]];
            deltas[visit] = InsertDelta(node, after[visit]);
            if (_load[trip] + _volume[node] > _capacity
                || _truckDayMinutes[trip / _tripsPerTruckDay] + deltas[visit] > _maxMinutes)
            {
                return;
            }

            delta += deltas[visit];
            mask |= 1 << pattern[visit];
        }

        if (!Accept(delta))
        {
            return;
        }

        for (var visit = 0; visit < frequency; visit++)
        {
            Insert(_firstVisit[order] + visit, after[visit], deltas[visit]);
        }

        _dayMask[order] = mask;
        SetPlanned(order, true);
        Commit(delta);
    }

    /// <summary>Haalt een order met al zijn bezoeken uit het plan; daar staat de strafkost tegenover.</summary>
    public void TryRemove()
    {
        if (_plannedCount == 0)
        {
            return;
        }

        var order = _orderList[_random.Next(_plannedCount)];
        var frequency = _frequency[order];
        Span<double> deltas = stackalloc double[frequency];
        var delta = _penalty[order];

        for (var visit = 0; visit < frequency; visit++)
        {
            var node = _firstVisit[order] + visit;
            deltas[visit] = RemoveDelta(node);
            // De matrix voldoet niet aan de driehoeksongelijkheid: ook weghalen kan een route langer maken.
            if (_truckDayMinutes[_trip[node] / _tripsPerTruckDay] + deltas[visit] > _maxMinutes)
            {
                return;
            }

            delta += deltas[visit];
        }

        if (!Accept(delta))
        {
            return;
        }

        for (var visit = 0; visit < frequency; visit++)
        {
            Remove(_firstVisit[order] + visit, deltas[visit]);
        }

        _dayMask[order] = 0;
        SetPlanned(order, false);
        Commit(delta);
    }

    /// <summary>Verplaatst één bezoek naar een andere plek: in dezelfde rit, een andere rit of een andere dag.</summary>
    public void TryShift()
    {
        if (_plannedCount == 0)
        {
            return;
        }

        var order = _orderList[_random.Next(_plannedCount)];
        var node = _firstVisit[order] + _random.Next(_frequency[order]);
        var after = RandomPosition();
        if (after == node || after == _previous[node])
        {
            return;
        }

        var fromTrip = _trip[node];
        var toTrip = _trip[after];
        var mask = _dayMask[order];
        if (DayOf(fromTrip) != DayOf(toTrip))
        {
            // Een andere dag mag alleen als de order daarna nog steeds een toegestaan patroon heeft.
            var toDay = 1 << DayOf(toTrip);
            if ((mask & toDay) != 0)
            {
                return;
            }

            mask = (mask ^ (1 << DayOf(fromTrip))) | toDay;
            if (!_allowedMask[_frequency[order], mask])
            {
                return;
            }
        }

        if (fromTrip != toTrip && _load[toTrip] + _volume[node] > _capacity)
        {
            return;
        }

        // Klopt omdat 'after' niet 'node' zelf of zijn voorganger is: weghalen verandert de opvolger van 'after' niet.
        var removeDelta = RemoveDelta(node);
        var insertDelta = InsertDelta(node, after);
        var fromTruckDay = fromTrip / _tripsPerTruckDay;
        var toTruckDay = toTrip / _tripsPerTruckDay;
        if (fromTruckDay == toTruckDay)
        {
            if (_truckDayMinutes[toTruckDay] + removeDelta + insertDelta > _maxMinutes)
            {
                return;
            }
        }
        else if (_truckDayMinutes[toTruckDay] + insertDelta > _maxMinutes
            || _truckDayMinutes[fromTruckDay] + removeDelta > _maxMinutes)
        {
            return;
        }

        if (!Accept(removeDelta + insertDelta))
        {
            return;
        }

        Remove(node, removeDelta);
        Insert(node, after, insertDelta);
        _dayMask[order] = mask;
        Commit(removeDelta + insertDelta);
    }

    /// <summary>Zet het beste gevonden plan om naar routes; 0 scheidt de ritten van één truckdag.</summary>
    public CollectionPlan BestPlan()
    {
        var plan = new CollectionPlan();
        var visitedIds = new HashSet<int>();

        for (var truckDay = 0; truckDay < _truckDayMinutes.Length; truckDay++)
        {
            var stops = new List<int>();
            for (var trip = truckDay * _tripsPerTruckDay; trip < (truckDay + 1) * _tripsPerTruckDay; trip++)
            {
                var node = _bestNext[Head(trip)];
                if (node != Tail(trip) && stops.Count > 0)
                {
                    stops.Add(0);
                }

                for (; node != Tail(trip); node = _bestNext[node])
                {
                    stops.Add(_orderId[_order[node]]);
                    visitedIds.Add(_orderId[_order[node]]);
                }
            }

            if (stops.Count > 0)
            {
                plan.Routes.Add(new CollectionRoute(
                    (CollectionDay)(truckDay / _truckCount), truckDay % _truckCount, stops));
            }
        }

        foreach (var addressId in _orderId.Where(id => !visitedIds.Contains(id)))
        {
            plan.SkippedAddressReasons[addressId] = _initialPlan.SkippedAddressReasons
                .GetValueOrDefault(addressId, PlanSkipReason.RemovedBySearch);
        }

        return plan;
    }

    private int Head(int trip) => _visitCount + 2 * trip;

    private int Tail(int trip) => _visitCount + 2 * trip + 1;

    private int DayOf(int trip) => trip / (_tripsPerTruckDay * _truckCount);

    private double Minutes(int from, int to) => _minutes[_location[from], _location[to]];

    /// <summary>Een willekeurige plek om achter in te voegen: een gepland bezoek of het begin van een rit.</summary>
    private int RandomPosition()
    {
        var choice = _random.Next(_plannedCount + _tripCount);
        if (choice >= _plannedCount)
        {
            return Head(choice - _plannedCount);
        }

        var order = _orderList[choice];
        return _firstVisit[order] + _random.Next(_frequency[order]);
    }

    private bool Accept(double delta) =>
        delta <= 0 || _random.NextDouble() < Math.Exp(-delta / Temperature);

    private void Commit(double delta)
    {
        _cost += delta;
        if (_cost < _bestCost - 1e-9)
        {
            // Alleen de opvolgers kopiëren is genoeg om het beste plan later terug te lezen.
            _bestCost = _cost;
            Array.Copy(_next, _bestNext, _next.Length);
        }
    }

    /// <summary>Extra minuten als 'node' achter 'after' komt; de eerste stop van een rit kost ook een stortbeurt.</summary>
    private double InsertDelta(int node, int after)
    {
        var following = _next[after];
        return Minutes(after, node) + Minutes(node, following) - Minutes(after, following)
            + _service[node]
            + (_stopCount[_trip[after]] == 0 ? _dumpMinutes : 0);
    }

    /// <summary>Verschil in minuten als 'node' verdwijnt; met de laatste stop vervalt ook de stortbeurt.</summary>
    private double RemoveDelta(int node)
    {
        var before = _previous[node];
        var following = _next[node];
        return Minutes(before, following) - Minutes(before, node) - Minutes(node, following)
            - _service[node]
            - (_stopCount[_trip[node]] == 1 ? _dumpMinutes : 0);
    }

    private void Insert(int node, int after, double delta)
    {
        var following = _next[after];
        var trip = _trip[after];
        _previous[node] = after;
        _next[node] = following;
        _next[after] = node;
        _previous[following] = node;
        _trip[node] = trip;
        _load[trip] += _volume[node];
        _stopCount[trip]++;
        _truckDayMinutes[trip / _tripsPerTruckDay] += delta;
    }

    private void Remove(int node, double delta)
    {
        var trip = _trip[node];
        _next[_previous[node]] = _next[node];
        _previous[_next[node]] = _previous[node];
        _trip[node] = -1;
        _load[trip] -= _volume[node];
        _stopCount[trip]--;
        _truckDayMinutes[trip / _tripsPerTruckDay] += delta;
    }

    private void SetPlanned(int order, bool planned)
    {
        // Wissel de order met de eerste ongeplande (of laatste geplande) en schuif de grens één op.
        var target = planned ? _plannedCount++ : --_plannedCount;
        var other = _orderList[target];
        var position = _orderPosition[order];
        _orderList[position] = other;
        _orderPosition[other] = position;
        _orderList[target] = order;
        _orderPosition[order] = target;
    }
}
