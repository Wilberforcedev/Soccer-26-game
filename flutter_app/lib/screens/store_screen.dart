import 'package:flutter/material.dart';

import '../models/club_player.dart';
import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_widgets.dart';
import '../widgets/segmented_tabs.dart';

class StoreScreen extends StatelessWidget {
  const StoreScreen({
    super.key,
    required this.selectedTab,
    required this.cardCount,
    required this.onSelectTab,
    required this.onBuyPlayer,
    required this.onBuyPack,
    required this.onCheckout,
  });

  final int selectedTab;
  final int cardCount;
  final ValueChanged<int> onSelectTab;
  final void Function(ClubPlayer player, int cost) onBuyPlayer;
  final void Function(int cost, {required String title}) onBuyPack;
  final VoidCallback onCheckout;

  @override
  Widget build(BuildContext context) => GamePage(
        eyebrow: 'BUILD YOUR ULTIMATE TEAM  •  $cardCount NEW CARDS',
        title: 'Store',
        children: [
          SegmentedTabs(
              labels: const ['PLAYERS', 'PACKS', 'COINS', 'SPECIAL'],
              selected: selectedTab,
              onSelect: onSelectTab),
          const SizedBox(height: 12),
          if (selectedTab == 0)
            _playerMarket()
          else if (selectedTab == 1)
            _packs()
          else if (selectedTab == 2)
            _coinPacks()
          else
            _specialOffers(),
        ],
      );

  Widget _playerMarket() => Column(children: [
        Row(children: [
          Expanded(
              child: _marketCard(
                  const ClubPlayer(
                      'Kylian Mbappé', 'MBAPPÉ', 'ST', 91, 97, 96, 82, 100),
                  country: 'FRA',
                  cost: 2500000,
                  tint: cyan)),
          const SizedBox(width: 8),
          Expanded(
              child: _marketCard(
                  const ClubPlayer(
                      'Mohamed Salah', 'SALAH', 'RW', 89, 91, 89, 84, 100),
                  country: 'EGY',
                  cost: 1800000,
                  tint: const Color(0xFFEF6C6C))),
        ]),
        const SizedBox(height: 8),
        Row(children: [
          Expanded(
              child: _marketCard(
                  const ClubPlayer('Jude Bellingham', 'BELLINGHAM', 'CM', 91,
                      80, 86, 88, 100),
                  country: 'ENG',
                  cost: 1200000,
                  tint: gold)),
          const SizedBox(width: 8),
          Expanded(
              child: _marketCard(
                  const ClubPlayer(
                      'Antonio Rüdiger', 'RÜDIGER', 'CB', 87, 78, 54, 76, 95),
                  country: 'GER',
                  cost: 1000000,
                  tint: const Color(0xFFAB8EFF))),
        ]),
        const SizedBox(height: 12),
        _packBanner(),
      ]);

  Widget _marketCard(
    ClubPlayer player, {
    required String country,
    required int cost,
    required Color tint,
  }) =>
      InkWell(
        onTap: () => onBuyPlayer(player, cost),
        borderRadius: BorderRadius.circular(15),
        child: Container(
            height: 185,
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(
                borderRadius: BorderRadius.circular(15),
                border: Border.all(color: line),
                gradient: LinearGradient(
                    begin: Alignment.topLeft,
                    end: Alignment.bottomRight,
                    colors: [
                      Color.alphaBlend(
                          tint.withValues(alpha: .20), const Color(0xFF0D2942)),
                      const Color(0xFF071522)
                    ])),
            child:
                Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                Text(player.rating.toString(),
                    style: const TextStyle(
                        fontSize: 18, fontWeight: FontWeight.w900)),
                const Icon(Icons.star, color: gold, size: 15)
              ]),
              Expanded(
                  child:
                      Center(child: PlayerSilhouette(size: 73, color: tint))),
              Text(player.shortName,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                      fontSize: 10, fontWeight: FontWeight.w900)),
              Text('${player.role}  •  $country',
                  style: const TextStyle(color: muted, fontSize: 8)),
              const SizedBox(height: 5),
              Row(children: [
                const Icon(Icons.monetization_on, size: 13, color: gold),
                const SizedBox(width: 4),
                Text(formatAmount(cost),
                    style: const TextStyle(
                        color: gold, fontWeight: FontWeight.w900, fontSize: 9))
              ]),
            ])),
      );

  Widget _packBanner() => Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(16),
          border: Border.all(color: const Color(0xFF703BD5)),
          gradient: const LinearGradient(colors: [
            Color(0xFF562D9E),
            Color(0xFF201343),
            Color(0xFF10182D)
          ])),
      child: Row(children: [
        const Icon(Icons.style, color: Color(0xFFE2CBFF), size: 50),
        const SizedBox(width: 12),
        const Expanded(
            child:
                Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('LEGENDARY PACK',
              style: TextStyle(fontWeight: FontWeight.w900, fontSize: 12)),
          SizedBox(height: 4),
          Text('5 players  •  84+ OVR',
              style: TextStyle(color: Color(0xFFD0C2E9), fontSize: 10)),
          SizedBox(height: 5),
          Text('◆  2,500',
              style: TextStyle(color: gold, fontWeight: FontWeight.w900))
        ])),
        SmallButton('OPEN', () => onBuyPack(2500, title: 'Legendary pack'))
      ]));

  Widget _packs() => Column(children: [
        _packBanner(),
        const SizedBox(height: 9),
        _packOffer(
            'GOLD PLAYER PACK', '3 players  •  80+ OVR', 750, Icons.style),
        const SizedBox(height: 8),
        _packOffer(
            'ELITE PACK', '3 players  •  86+ OVR', 1500, Icons.auto_awesome),
        const SizedBox(height: 8),
        _packOffer('LEGENDARY PACK', '5 players  •  84+ OVR', 2500,
            Icons.workspace_premium),
      ]);

  Widget _packOffer(String title, String desc, int cost, IconData icon) =>
      GamePanel(Row(children: [
        IconTile(icon, gold, 46),
        const SizedBox(width: 10),
        Expanded(
            child:
                Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(title,
              style:
                  const TextStyle(fontWeight: FontWeight.w900, fontSize: 11)),
          Text(desc, style: const TextStyle(color: muted, fontSize: 10))
        ])),
        SmallButton(
            // The shell draws the reward. Only the price and title reach it,
            // so changing the offer description cannot change the draw.
            '◆ ${formatAmount(cost)}', () => onBuyPack(cost, title: title))
      ]));

  Widget _coinPacks() => Column(children: [
        _walletCard(Icons.monetization_on, '250,000', '€2.99', gold),
        const SizedBox(height: 8),
        _walletCard(Icons.monetization_on, '1,000,000', '€9.99', gold),
        const SizedBox(height: 8),
        _walletCard(Icons.monetization_on, '3,000,000', '€24.99', gold),
      ]);

  Widget _walletCard(IconData icon, String amount, String price, Color color) =>
      GamePanel(Row(children: [
        IconTile(icon, color, 46),
        const SizedBox(width: 10),
        Expanded(
            child: Text(amount,
                style: const TextStyle(
                    fontWeight: FontWeight.w900, fontSize: 16))),
        SmallButton(price, onCheckout)
      ]));

  Widget _specialOffers() => Column(children: [
        _packBanner(),
        const SizedBox(height: 9),
        GamePanel(const Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('WEEKLY ELITE OFFER',
                  style: TextStyle(
                      color: cyan,
                      fontSize: 10,
                      fontWeight: FontWeight.w900,
                      letterSpacing: 1.2)),
              SizedBox(height: 6),
              Text('Limited time: Elite player + 1,000 gems',
                  style: TextStyle(fontWeight: FontWeight.w900)),
              SizedBox(height: 5),
              Text('Offer refreshes in 18:42:07',
                  style: TextStyle(color: muted, fontSize: 10))
            ])),
        const SizedBox(height: 10),
        ActionButton('CLAIM OFFER · 1,000 ◆', Icons.redeem,
            () => onBuyPack(1000, title: 'Weekly elite offer')),
      ]);
}
